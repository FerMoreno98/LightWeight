# Fotos de progreso (BodyMetrics)

Plan acordado el 24-11-2026. Implementado en la rama `photos/gemini`. Opciones de UI estudiadas: https://claude.ai/artifact/FgTYeZUsbJn3CuKuLH5kGc (elegida la **opción A**).

## Objetivo

Subir fotos del cuerpo con su fecha y compararlas a lo largo del tiempo. **Solo el dueño puede verlas**: ni el servidor ni el administrador (aunque entre por SSH, abra la base de datos o las copias de seguridad).

**Excepción posterior (23-12-2026):** la estimación de % graso con IA. Es opcional y, con consentimiento en cada uso, el navegador envía una copia descifrada y reducida de las fotos elegidas, que pasa por la API hasta Anthropic sin guardarse. Las fotos almacenadas siguen cifradas.

## Decisiones

| Tema | Decisión |
|------|----------|
| Dónde vive | Pestaña **Fotos** en Medidas, entre Pliegues y Evolución |
| UI | **Opción A**: galería por check-in + comparar dos fotos lado a lado. Sin deslizador ni línea de tiempo por ahora |
| Check-in | Fotos del mismo día. No existe en el backend: es agrupar por fecha en la UI |
| Pose | Frontal, lateral, espalda. Una por foto |
| Privacidad | Cifrado de extremo a extremo en el navegador (WebCrypto) |
| Contraseña | Una **contraseña de fotos** aparte de la del login |
| Recordar | Una vez por dispositivo (IndexedDB, clave no exportable). Se borra al cerrar sesión y caduca a los 30 días sin uso |
| Olvido | **Sin clave de recuperación.** Botón para borrar todo: modal en el que hay que escribir *"Estoy seguro de que quiero borrar mis imágenes permanentemente"*. Borra fotos y caja, y se crea una contraseña nueva para seguir subiendo |
| Procesado de imagen | En el navegador (canvas). El backend no usa ninguna librería de imágenes |
| Eventos | Ninguno hacia el Dashboard. No entra en el rebuild |

## Cómo funciona el cifrado

Cifrado de sobre: una clave cifra las fotos y esa clave se guarda cifrada con la contraseña.

- **Clave de fotos:** AES-GCM de 256 bits, aleatoria, generada en el navegador una vez. Cifra todas las fotos del usuario.
- **Clave derivada:** PBKDF2-SHA256(contraseña, sal aleatoria de 16 bytes, 600.000 iteraciones). Envuelve la clave de fotos.
- **En el servidor, por usuario (`PhotoVault`):** `Salt`, `Iterations`, `WrappedKey` (clave de fotos cifrada, con su IV). Sin la contraseña no sirve de nada.
- **Contraseña incorrecta:** el descifrado de `WrappedKey` falla (AES-GCM lo detecta). El servidor nunca ve la contraseña.
- **Formato de cada archivo cifrado:** `[versión 1 byte][IV 12 bytes][datos cifrados + etiqueta GCM]`. IV nuevo por archivo.
- **Lo que el servidor sí ve:** fecha, pose, cuántas fotos hay y cuánto ocupan. Nunca el contenido.
- **Límite asumido:** si se publicara a propósito un JavaScript malicioso podría capturar la clave. La CSP (`connect-src 'self'`) impide mandarla a otro dominio.

### Flujos

1. **Crear la caja (primera vez):** el usuario elige contraseña → el navegador genera clave de fotos y sal → deriva → envuelve → `POST /vault`.
2. **Desbloquear:** `GET /vault` → derivar con la contraseña → desenvolver como **no exportable** → guardar en IndexedDB con la fecha de último uso.
3. **Subir:** `createImageBitmap(file, { imageOrientation: 'from-image' })` → canvas a 1600 px (vista) y 400 px (miniatura) → `toBlob` WebP/JPEG (al redibujar se pierde el EXIF, GPS incluido) → cifrar cada una → `POST` multipart con los dos blobs + `takenAt` + `pose`. Una petición por foto.
4. **Ver:** `GET /photos` (metadatos) → `GET /photos/{id}/file?size=thumb|view` con `HttpClient` (lleva el token) → descifrar → `URL.createObjectURL` → `<img>`. Revocar las URLs al destruir el componente.
5. **Cambiar contraseña:** desbloquear → envolver la misma clave con la nueva → `PUT /vault`. Las fotos no se tocan.
6. **Olvidé la contraseña:** modal con la frase → `DELETE /vault` → el servidor borra todas las fotos, sus archivos y la caja → flujo 1.
7. **Cerrar sesión:** borrar la clave de IndexedDB.

## Backend

### Dominio
- **`PhotoVault`** (AggregateRoot): `UserId` (único), `Salt`, `Iterations`, `WrappedKey`, `CreatedAt`. Métodos: `Create`, `ChangePassword(salt, iterations, wrappedKey)`.
- **`ProgressPhoto`** (AggregateRoot): `UserId`, `TakenAt` (UTC, no en el futuro, `MeasurementRules`), `Pose` (`PhotoPose`: `Front`, `Side`, `Back`), `StorageKey` (`{userId}/{photoId}`, nunca una URL ni el nombre que manda el usuario), `ThumbSize`, `ViewSize` (bytes), `UploadedAt`. Métodos: `Create`, `Correct(takenAt, pose)`, `Delete()`.
- No se puede subir una foto sin caja.

### Casos de uso
- `CreatePhotoVault`, `ChangePhotoVaultPassword`, `ResetPhotoVault` (borra todas las fotos y la caja).
- `UploadProgressPhoto`, `CorrectProgressPhoto` (fecha o pose), `DeleteProgressPhoto`.
- Queries: `GetPhotoVault`, `GetProgressPhotos` (**todas**, no las últimas 10: el comparador necesita todo el historial; paginar por fecha si un día pesa), `GetProgressPhotoFile`.

### Endpoints (`/api/bodymetrics`, con autorización)
| Método | Ruta | |
|---|---|---|
| GET / POST / PUT / DELETE | `/photos/vault` | Leer, crear, cambiar contraseña, reiniciar (borra todo) |
| GET | `/photos` | Metadatos ordenados por fecha |
| POST | `/photos` | `multipart/form-data`: `thumb`, `view` (cifrados), `takenAt`, `pose` |
| GET | `/photos/{id}/file?size=thumb\|view` | Bytes cifrados (`application/octet-stream`, `Cache-Control: private, no-store`). Comprueba el dueño |
| PUT | `/photos/{id}` | Corregir fecha o pose |
| DELETE | `/photos/{id}` | Borra la fila y después los archivos |

### Almacenamiento
- Interfaz `IPhotoStorage` (`SaveAsync`, `OpenAsync`, `DeleteAsync`, `DeleteAllOfUserAsync`) en Application; implementación en disco en Infrastructure.
- Archivos: `/data/photos/{userId}/{photoId}.thumb` y `.view`. Volumen Docker nuevo en `docker-compose.prod.yaml` (y el de desarrollo).
- **Orden sin outbox:** subir = archivos primero, fila después (si falla la fila, borrar archivos en el `catch`). Borrar = fila primero, archivos después. Pasada nocturna que borre archivos sin fila.
- Límites: tamaño por archivo (p. ej. 3 MB ya comprimido) en Kestrel y `request_body` de Caddy; máximo de fotos por usuario (p. ej. 300).
- El backend no puede validar que sea una imagen (está cifrada): solo tamaño y cuota.

### Base de datos
- Tablas `bodymetrics_PhotoVaults` y `bodymetrics_ProgressPhotos` (índice `UserId, TakenAt`).
- Migraciones `2026101410xx` siguientes a las existentes (la última es `202610141003`).

### Despliegue
- Volumen de fotos dentro del plan de copias de seguridad (paso 10 de `Deployment.md`). Las copias solo contienen datos cifrados.
- Apuntar en `Deployment.md` el volumen y los límites de tamaño.

## Frontend (`Modules/BodyMetrics`)

- **Servicio de cifrado** (`photo-crypto.service.ts`): derivar, envolver/desenvolver, cifrar/descifrar, guardar la clave en IndexedDB (con fecha de uso, caducidad 30 días). Sin librerías: WebCrypto + IndexedDB.
- **Procesado** (`photo-processing.ts`): orientar, redimensionar, recodificar. Leer la fecha EXIF no se hará en la primera versión (por defecto, hoy).
- **Pestaña Fotos:**
  - Sin caja: pantalla para crear la contraseña de fotos (con aviso: "si la olvidas, solo podrás borrar tus fotos y empezar de nuevo").
  - Con caja y bloqueada: pedir contraseña + enlace "He olvidado la contraseña" → modal con la frase.
  - Desbloqueada: galería por check-in (más reciente arriba, tres columnas por pose, filtro de pose), botón **+ Check-in**.
  - Elegir dos fotos → hoja de comparación lado a lado con chips de peso y cintura (medida más cercana a cada fecha, de los datos que ya hay).
  - Por foto: corregir fecha/pose y eliminar.
- **Subida:** hoja con la fecha (hoy por defecto) y tres huecos, uno por pose; se puede rellenar solo uno. `<input type="file" accept="image/*">` (en móvil ofrece cámara o galería). La foto anterior de esa pose en transparencia como guía queda como mejora posterior.
- **Cerrar sesión** borra la clave del IndexedDB (engancharlo al logout de `Core/Auth`).
- La CSP ya permite `img-src blob:`.

## Orden de trabajo propuesto

1. [x] Backend: dominio + migraciones + `IPhotoStorage` + casos de uso + endpoints + pasada nocturna de huérfanos + tests.
2. [x] Frontend: servicio de cifrado y procesado (con tests de ida y vuelta: cifrar → descifrar).
3. [x] Frontend: crear caja / desbloquear / cambiar contraseña / reiniciar.
4. [x] Frontend: subida y galería.
5. [x] Frontend: comparación lado a lado.
6. [x] Compose (volumen), límites en Caddy/nginx, copias de seguridad y documentación.
