import { inject, InjectionToken, Service } from '@angular/core';

/** Callback invoked whenever the authenticated session is cleared (logout or expired refresh cookie) */
export type SessionCleanupHook = () => void | Promise<void>;

/** Multi-provider token so feature modules can purge local device secrets on logout without Core/Auth depending on them */
export const SESSION_CLEANUP_HOOKS = new InjectionToken<readonly SessionCleanupHook[]>('SESSION_CLEANUP_HOOKS');

@Service()
export class TokenStorageService {
    // el access token vive en la ram, si el usuario recarga la pagina, se pierde
    private AccessToken: string | null = null;
    private cleanupHooks = inject(SESSION_CLEANUP_HOOKS, { optional: true }) ?? [];

    setAccessToken(accessToken: string) {
        this.AccessToken = accessToken;
    }

    getAccessToken(): string | null {
        return this.AccessToken;
    }

    clear() {
        this.AccessToken = null;
        for (const hook of this.cleanupHooks) {
            try {
                const result = hook();
                if (result instanceof Promise) {
                    void result.catch(() => undefined);
                }
            } catch {
                // Local cleanup must never block session termination
            }
        }
    }
}
