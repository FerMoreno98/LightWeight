import { inject, Injector, ApplicationConfig, provideBrowserGlobalErrorListeners, provideAppInitializer } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './Core/Auth/auth.interceptor';
import { SESSION_CLEANUP_HOOKS } from './Core/Auth/token-storage.service';
import { AuthStore } from './Modules/Auth/state/auth.store';
import { PhotoCryptoService } from './Modules/BodyMetrics/data/photo-crypto.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    // Al recargar la pagina, recupera el access token con la cookie de refresh
    provideAppInitializer(() => inject(AuthStore).restoreSession()),
    // Al cerrar sesión (o caducar la cookie de refresh), borra la clave de fotos de RAM e IndexedDB
    {
      provide: SESSION_CLEANUP_HOOKS,
      multi: true,
      useFactory: () => {
        const injector = inject(Injector);
        return () => injector.get(PhotoCryptoService).clearLocalKey();
      },
    }
  ]
};
