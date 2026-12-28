import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { canEditTraining, MCP_READ_SCOPE, TRAINING_WRITE_SCOPE } from '../../data/mcp-scopes';
import {
  OAuthApiService,
  OAuthAuthorizationInfo,
  OAuthAuthorizeParams,
} from '../../data/oauth-api.service';

/**
 * OAuth 2.1 consent screen for remote MCP clients (Claude.ai, ChatGPT, etc.).
 * Protected by profileCompletedGuard: unauthenticated users are redirected through OTP login
 * and returned here with all OAuth query parameters intact via returnUrl.
 */
@Component({
  selector: 'app-oauth-authorize-page',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './oauth-authorize-page.html',
})
export class OAuthAuthorizePage implements OnInit {
  private route = inject(ActivatedRoute);
  private oauthApi = inject(OAuthApiService);

  private params: OAuthAuthorizeParams | null = null;

  loading = signal(true);
  busy = signal(false);
  info = signal<OAuthAuthorizationInfo | null>(null);
  error = signal<string | null>(null);

  /** Whether the app asks for editing. It is only granted if the user ticks it */
  asksForEditing = computed(() => canEditTraining(this.info()?.scopes ?? []));
  allowEditing = signal(false);

  async ngOnInit() {
    const q = this.route.snapshot.queryParamMap;
    this.params = {
      clientId: q.get('client_id') ?? '',
      redirectUri: q.get('redirect_uri') ?? '',
      responseType: q.get('response_type') ?? '',
      codeChallenge: q.get('code_challenge') ?? '',
      codeChallengeMethod: q.get('code_challenge_method') ?? '',
      scope: q.get('scope'),
      state: q.get('state'),
      resource: q.get('resource'),
    };

    try {
      const result = await firstValueFrom(this.oauthApi.getAuthorizationInfo(this.params));
      this.info.set(result);
    } catch (err) {
      // Per OAuth 2.1 §4.1.2.1: never redirect back to an unvalidated redirect_uri
      this.error.set(this.extractErrorMessage(err, 'La solicitud de autorización no es válida o ha caducado.'));
    } finally {
      this.loading.set(false);
    }
  }

  async approve() {
    if (!this.params || !this.info() || this.busy()) return;
    this.busy.set(true);
    this.error.set(null);

    try {
      const result = await firstValueFrom(this.oauthApi.approveAuthorization({ ...this.params, scope: this.grantedScope() }));
      window.location.href = result.redirectUrl;
    } catch (err) {
      this.error.set(this.extractErrorMessage(err, 'No se ha podido completar la autorización.'));
      this.busy.set(false);
    }
  }

  private grantedScope(): string {
    return this.asksForEditing() && this.allowEditing()
      ? `${MCP_READ_SCOPE} ${TRAINING_WRITE_SCOPE}`
      : MCP_READ_SCOPE;
  }

  deny() {
    const validated = this.info();
    if (!validated || this.busy()) return;
    this.busy.set(true);

    const callback = new URL(validated.redirectUri);
    callback.searchParams.set('error', 'access_denied');
    callback.searchParams.set('error_description', 'The user denied the authorization request');
    if (this.params?.state) callback.searchParams.set('state', this.params.state);
    callback.searchParams.set('iss', validated.issuer);

    window.location.href = callback.toString();
  }

  private extractErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const desc = err.error?.error_description ?? err.error?.detail;
      if (typeof desc === 'string' && desc.trim()) return desc;
    }
    return fallback;
  }
}
