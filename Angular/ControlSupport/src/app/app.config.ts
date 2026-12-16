import {
  ApplicationConfig,
  EnvironmentInjector,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';
import { AuthStore } from './core/auth/auth.store';
import { AppConfigService } from './core/config/app-config.service';
import { erroresApiInterceptor } from './core/errores/errores-api.interceptor';
import { LanguageService } from './core/idioma/idioma.service';
import { provideIdioma } from './core/idioma/provide-idioma';
import { PreferenciasUsuarioService } from './core/preferencias/preferencias-usuario.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Antes de la primera pantalla: config.json; con sus idiomas, el idioma inicial con sus textos; y la
    // sesión, si la cookie de refresh sigue vigente (con sus preferencias). Así los guards deciden con el
    // estado resuelto. Van en un solo initializer porque cada paso necesita el anterior.
    provideAppInitializer(async () => {
      const injector = inject(EnvironmentInjector);
      await inject(AppConfigService).load();
      await injector.get(LanguageService).initialize();
      const session = await injector.get(AuthStore).restoreSession();
      if (session) {
        await injector.get(PreferenciasUsuarioService).applyProfile(session.preferencias);
      }
    }),
    // El de errores es el externo: ve el resultado final después de la renovación de la sesión.
    provideHttpClient(withFetch(), withInterceptors([erroresApiInterceptor, authInterceptor])),
    provideRouter(routes),
    provideIdioma(),
  ],
};
