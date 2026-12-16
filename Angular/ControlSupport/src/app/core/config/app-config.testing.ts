import { Provider, signal } from '@angular/core';
import { AppConfig, AppConfigService } from './app-config.service';

/** Configuración válida para pruebas unitarias (mismos valores que public/config/config.json). */
export const TEST_APP_CONFIG: AppConfig = {
  apiBaseUrl: 'http://localhost:5043/api/',
  apiVersion: 'v1',
  defaultLanguage: 'es',
  supportedLanguages: ['es', 'en'],
  dateFormat: 'dd/MM/yyyy',
  timeZone: 'America/Lima',
  toastDurationMs: 4000,
  maxUploadSizeMb: 10,
};

/** Reemplaza AppConfigService por una configuración ya cargada (solo para pruebas). */
export function provideTestAppConfig(overrides: Partial<AppConfig> = {}): Provider {
  const config: AppConfig = { ...TEST_APP_CONFIG, ...overrides };
  return {
    provide: AppConfigService,
    useValue: { value: config, config: signal(config).asReadonly(), load: () => Promise.resolve() },
  };
}
