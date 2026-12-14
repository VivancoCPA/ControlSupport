import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideHttpClient, withFetch } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { routes } from './app.routes';
import { AppConfigService } from './core/config/app-config.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // La configuración en tiempo de ejecución se carga antes de mostrar la primera pantalla.
    provideAppInitializer(() => inject(AppConfigService).load()),
    provideHttpClient(withFetch()),
    provideRouter(routes),
  ],
};
