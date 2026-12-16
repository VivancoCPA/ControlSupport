import { AppConfig } from '../config/app-config.service';

/** URL completa de un endpoint de la API: {apiBaseUrl}{apiVersion}/{ruta}, por ejemplo /api/v1/perfil. */
export function buildApiUrl(config: AppConfig, path: string): string {
  return `${config.apiBaseUrl}${config.apiVersion}/${path}`;
}

/** La petición va a la API de la aplicación (y no a otro servidor ni a los archivos de la SPA). */
export function isApiUrl(config: AppConfig, url: string): boolean {
  return url.startsWith(config.apiBaseUrl);
}
