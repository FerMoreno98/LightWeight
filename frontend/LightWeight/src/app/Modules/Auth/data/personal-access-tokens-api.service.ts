import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../Environments/Environment';

export interface PersonalAccessTokenSummary {
  id: string;
  name: string;
  tokenPrefix: string;
  scopes: string[];
  createdAt: string;
  expiresAt: string | null;
  lastUsedAt: string | null;
  revokedAt: string | null;
  isActive: boolean;
}

export interface CreatePersonalAccessTokenResult {
  id: string;
  name: string;
  tokenPrefix: string;
  plainToken: string;
  scopes: string[];
  createdAt: string;
  expiresAt: string | null;
}

@Service()
export class PersonalAccessTokensApiService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/auth/tokens`;

  list(): Observable<PersonalAccessTokenSummary[]> {
    return this.http.get<PersonalAccessTokenSummary[]>(this.baseUrl);
  }

  create(
    name: string,
    expiresAt: string | null = null,
    allowTrainingWrite = false
  ): Observable<CreatePersonalAccessTokenResult> {
    return this.http.post<CreatePersonalAccessTokenResult>(this.baseUrl, { name, expiresAt, allowTrainingWrite });
  }

  revoke(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}
