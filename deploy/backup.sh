#!/usr/bin/env bash
# Daily copy of the database and encrypted progress photos to storage outside the server. Run by the systemd timer
# deploy/systemd/lightweight-backup.timer; it can also be run by hand:
#   /opt/lightweight/deploy/backup.sh
#
#   pg_dump    ──► gzip ──► age (public key) ──► rclone ──► BACKUP_REMOTE/lightweight-<date>.sql.gz.age
#   /data/photos ──► tar  ──► age (public key) ──► rclone ──► BACKUP_REMOTE/lightweight-photos-<date>.tar.age
#
# - Encrypted with the PUBLIC key only. The private key is not on the server (it lives in the
#   password manager), so whoever gets into the storage account, or into this server, cannot
#   read the copies already uploaded. Progress photos are already E2E-encrypted by the browser;
#   wrapping the tar with age hides filenames and file counts too (no gzip: ciphertext does not compress).
# - How long copies are kept is decided by the bucket (lifecycle rule), not by this script.
# - If BACKUP_PING_URL is set (healthchecks.io), it is pinged on success and on failure. When a
#   day goes by without a ping, healthchecks.io sends an email: a copy that fails is noticed.
#
# Settings, in .env (next to docker-compose.prod.yaml):
#   BACKUP_REMOTE         rclone remote and path, e.g. b2:lightweight-backups
#   BACKUP_AGE_RECIPIENT  age public key (age1...)
#   BACKUP_PING_URL       optional, healthchecks.io URL
set -Eeuo pipefail

root="$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd)"
cd "$root"

# Reads one value from .env without running it as shell code (a value with $ would break "source")
conf() {
  grep -E "^$1=" .env | tail -n 1 | cut -d= -f2- | sed -e "s/^['\"]//" -e "s/['\"]\$//"
}

remote="$(conf BACKUP_REMOTE || true)"
recipient="$(conf BACKUP_AGE_RECIPIENT || true)"
ping="$(conf BACKUP_PING_URL || true)"

ping_url() {
  if [ -n "$ping" ]; then
    curl -fsS -m 10 --retry 3 "$ping$1" > /dev/null || true
  fi
}
trap 'echo "!! Copia fallida" >&2; ping_url /fail' ERR

if [ -z "$remote" ] || [[ "$recipient" != age1* ]]; then
  echo "!! Faltan BACKUP_REMOTE o BACKUP_AGE_RECIPIENT (age1...) en .env" >&2
  false
fi

ping_url /start

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
stamp="$(date -u +%Y%m%d-%H%M%S)"
file="lightweight-$stamp.sql.gz.age"

echo "==> Copia de la BD"
docker compose -f docker-compose.prod.yaml exec -T db pg_dump -U postgres lightweight \
  | gzip \
  | age -r "$recipient" > "$tmp/$file"

# An empty database still gives a few KB; less means pg_dump wrote nothing
size="$(stat -c %s "$tmp/$file")"
if [ "$size" -lt 1024 ]; then
  echo "!! La copia ocupa $size bytes: algo ha ido mal" >&2
  false
fi

echo "==> Subiendo $file ($((size / 1024)) KB) a $remote"
rclone copyto "$tmp/$file" "$remote/$file"

# Progress photos volume (already E2E encrypted per user; skip cleanly while no photos exist yet)
if [ -n "$(docker compose -f docker-compose.prod.yaml exec -T api sh -c 'ls -A /data/photos 2>/dev/null | head -n 1')" ]; then
  photos_file="lightweight-photos-$stamp.tar.age"
  echo "==> Copia de fotos cifradas (/data/photos)"
  docker compose -f docker-compose.prod.yaml exec -T api tar -cf - -C /data/photos . \
    | age -r "$recipient" > "$tmp/$photos_file"

  photos_size="$(stat -c %s "$tmp/$photos_file")"
  echo "==> Subiendo $photos_file ($((photos_size / 1024)) KB) a $remote"
  rclone copyto "$tmp/$photos_file" "$remote/$photos_file"
else
  echo "==> Sin fotos en /data/photos: se omite la copia de fotos"
fi

ping_url ""
echo "==> Copia hecha: $file"
