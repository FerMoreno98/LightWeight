import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../../../Environments/Environment';
import { ConfirmDialog } from '../../../../Shared/confirm-dialog/confirm-dialog';
import { canEditTraining } from '../../data/mcp-scopes';
import {
  OAuthApiService,
  UserOAuthConnectionSummary,
} from '../../data/oauth-api.service';
import {
  CreatePersonalAccessTokenResult,
  PersonalAccessTokensApiService,
  PersonalAccessTokenSummary,
} from '../../data/personal-access-tokens-api.service';

type ExpiryPreset = 'none' | '30d' | '90d' | '365d';

/**
 * Manages Personal Access Tokens (PATs) and connected apps of MCP clients from the Profile page.
 * Owned by the Auth module on the backend, embedded in Profile like FatSecretCard and TrainingLocationsCard.
 */
@Component({
  selector: 'app-mcp-tokens-card',
  standalone: true,
  imports: [FormsModule, ConfirmDialog],
  templateUrl: './mcp-tokens-card.html',
})
export class McpTokensCard implements OnInit {
  private api = inject(PersonalAccessTokensApiService);
  private oauthApi = inject(OAuthApiService);

  connections = signal<UserOAuthConnectionSummary[]>([]);
  tokens = signal<PersonalAccessTokenSummary[]>([]);
  activeTokens = computed(() => this.tokens().filter((t) => t.isActive));
  inactiveTokens = computed(() => this.tokens().filter((t) => !t.isActive));

  loading = signal(true);
  busy = signal(false);
  error = signal<string | null>(null);
  showInactive = signal(false);

  newName = '';
  expiryPreset: ExpiryPreset = 'none';
  /** Off by default and after creating each token, so editing is always a deliberate choice */
  allowTrainingWrite = false;

  protected readonly canEdit = canEditTraining;

  createdToken = signal<CreatePersonalAccessTokenResult | null>(null);
  copiedField = signal<'url' | 'token' | 'config' | null>(null);
  revoking = signal<PersonalAccessTokenSummary | null>(null);
  disconnecting = signal<UserOAuthConnectionSummary | null>(null);

  mcpUrl = computed(() => {
    const origin = typeof window !== 'undefined' ? window.location.origin : 'https://tu-dominio.com';
    return new URL(`${environment.apiUrl}/mcp`, origin).toString();
  });

  mcpConfigSnippet = computed(() => {
    const created = this.createdToken();
    if (!created) return '';
    return JSON.stringify(
      {
        mcpServers: {
          lightweight: {
            url: this.mcpUrl(),
            headers: {
              Authorization: `Bearer ${created.plainToken}`,
            },
          },
        },
      },
      null,
      2
    );
  });

  async ngOnInit() {
    await this.load();
  }

  async load() {
    this.loading.set(true);
    this.error.set(null);
    try {
      const [list, conns] = await Promise.all([
        firstValueFrom(this.api.list()),
        firstValueFrom(this.oauthApi.listConnections()),
      ]);
      this.tokens.set(list);
      this.connections.set(conns);
    } catch {
      this.error.set('No se han podido cargar tus accesos MCP.');
    } finally {
      this.loading.set(false);
    }
  }

  async create() {
    const trimmed = this.newName.trim();
    if (!trimmed || this.busy()) return;

    this.busy.set(true);
    this.error.set(null);
    this.copiedField.set(null);

    try {
      const expiresAt = this.computeExpiresAt(this.expiryPreset);
      const created = await firstValueFrom(this.api.create(trimmed, expiresAt, this.allowTrainingWrite));
      this.createdToken.set(created);
      this.newName = '';
      this.expiryPreset = 'none';
      this.allowTrainingWrite = false;
      const list = await firstValueFrom(this.api.list());
      this.tokens.set(list);
    } catch (err) {
      this.error.set(this.extractErrorMessage(err, 'No se ha podido crear el token.'));
    } finally {
      this.busy.set(false);
    }
  }

  dismissCreatedToken() {
    this.createdToken.set(null);
    this.copiedField.set(null);
  }

  async copyText(value: string, field: 'url' | 'token' | 'config') {
    try {
      await navigator.clipboard.writeText(value);
      this.copiedField.set(field);
      setTimeout(() => {
        if (this.copiedField() === field) this.copiedField.set(null);
      }, 2500);
    } catch {
      this.error.set('No se pudo copiar al portapapeles. Selecciónalo manualmente.');
    }
  }

  askRevoke(token: PersonalAccessTokenSummary) {
    this.error.set(null);
    this.revoking.set(token);
  }

  askDisconnect(connection: UserOAuthConnectionSummary) {
    this.error.set(null);
    this.disconnecting.set(connection);
  }

  async confirmDisconnect() {
    const target = this.disconnecting();
    if (!target || this.busy()) return;

    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.oauthApi.disconnect(target.familyId));
      const conns = await firstValueFrom(this.oauthApi.listConnections());
      this.connections.set(conns);
    } catch (err) {
      this.error.set(this.extractErrorMessage(err, 'No se ha podido desconectar la aplicación.'));
    } finally {
      this.busy.set(false);
      this.disconnecting.set(null);
    }
  }

  async confirmRevoke() {
    const target = this.revoking();
    if (!target || this.busy()) return;

    this.busy.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(this.api.revoke(target.id));
      if (this.createdToken()?.id === target.id) {
        this.dismissCreatedToken();
      }
      const list = await firstValueFrom(this.api.list());
      this.tokens.set(list);
    } catch (err) {
      this.error.set(this.extractErrorMessage(err, 'No se ha podido revocar el token.'));
    } finally {
      this.busy.set(false);
      this.revoking.set(null);
    }
  }

  formatDate(iso: string): string {
    return new Date(iso).toLocaleDateString('es-ES', {
      day: 'numeric',
      month: 'short',
      year: 'numeric',
    });
  }

  private computeExpiresAt(preset: ExpiryPreset): string | null {
    if (preset === 'none') return null;
    const days = preset === '30d' ? 30 : preset === '90d' ? 90 : 365;
    const date = new Date(Date.now() + days * 24 * 60 * 60 * 1000);
    return date.toISOString();
  }

  private extractErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const detail = err.error?.detail;
      if (typeof detail === 'string' && detail.trim()) return detail;
    }
    return fallback;
  }
}
