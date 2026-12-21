import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../Environments/Environment';

export interface OAuthAuthorizeParams {
  clientId: string;
  redirectUri: string;
  responseType: string;
  codeChallenge: string;
  codeChallengeMethod: string;
  scope: string | null;
  state: string | null;
  resource: string | null;
}

export interface OAuthAuthorizationInfo {
  clientId: string;
  clientName: string;
  redirectUri: string;
  redirectHost: string;
  scopes: string[];
  resource: string;
  issuer: string;
}

export interface ApproveOAuthAuthorizationResponse {
  redirectUrl: string;
}

export interface UserOAuthConnectionSummary {
  familyId: string;
  clientId: string;
  clientName: string;
  scopes: string[];
  connectedAt: string;
  expiresAt: string;
}

@Service()
export class OAuthApiService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/auth/oauth`;

  getAuthorizationInfo(params: OAuthAuthorizeParams): Observable<OAuthAuthorizationInfo> {
    let httpParams = new HttpParams()
      .set('client_id', params.clientId)
      .set('redirect_uri', params.redirectUri)
      .set('response_type', params.responseType)
      .set('code_challenge', params.codeChallenge)
      .set('code_challenge_method', params.codeChallengeMethod);

    if (params.scope) httpParams = httpParams.set('scope', params.scope);
    if (params.resource) httpParams = httpParams.set('resource', params.resource);

    return this.http.get<OAuthAuthorizationInfo>(`${this.baseUrl}/authorize-info`, { params: httpParams });
  }

  approveAuthorization(params: OAuthAuthorizeParams): Observable<ApproveOAuthAuthorizationResponse> {
    return this.http.post<ApproveOAuthAuthorizationResponse>(`${this.baseUrl}/approve`, {
      clientId: params.clientId,
      redirectUri: params.redirectUri,
      responseType: params.responseType,
      codeChallenge: params.codeChallenge,
      codeChallengeMethod: params.codeChallengeMethod,
      scope: params.scope,
      state: params.state,
      resource: params.resource,
    });
  }

  listConnections(): Observable<UserOAuthConnectionSummary[]> {
    return this.http.get<UserOAuthConnectionSummary[]>(`${this.baseUrl}/connections`);
  }

  disconnect(familyId: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/connections/${familyId}`);
  }
}
