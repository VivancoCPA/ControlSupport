import { Injectable, signal } from '@angular/core';

export type SupportedLanguage = 'es' | 'en';

/** Configuración en tiempo de ejecución (ARQUITECTURA §4.5): public/config/config.json. */
export interface AppConfig {
  apiBaseUrl: string;
  apiVersion: string;
  defaultLanguage: SupportedLanguage;
  supportedLanguages: SupportedLanguage[];
  dateFormat: string;
  timeZone: string;
  toastDurationMs: number;
  maxUploadSizeMb: number;
}

export const CONFIG_FILE_PATH = 'config/config.json';

const SUPPORTED_LANGUAGES: readonly SupportedLanguage[] = ['es', 'en'];

/**
 * Carga la configuración antes del arranque (provideAppInitializer). La misma compilación sirve para
 * todos los entornos: en el servidor solo se reemplaza config.json.
 * Usa fetch y no HttpClient para no pasar por los interceptores de la aplicación.
 */
@Injectable({ providedIn: 'root' })
export class AppConfigService {
  private readonly loadedConfig = signal<AppConfig | null>(null);

  /** Configuración cargada, o null si todavía no se cargó. */
  readonly config = this.loadedConfig.asReadonly();

  /** Configuración cargada. Falla si se lee antes de load(). */
  get value(): AppConfig {
    const config = this.loadedConfig();
    if (config === null) {
      throw new Error('AppConfigService: se leyó la configuración antes de cargarla.');
    }
    return config;
  }

  async load(): Promise<void> {
    const url = new URL(CONFIG_FILE_PATH, document.baseURI);
    const response = await fetch(url, { cache: 'no-store' });
    if (!response.ok) {
      throw new Error(`AppConfigService: no se pudo descargar ${url} (HTTP ${response.status}).`);
    }
    const rawConfig: unknown = await response.json();
    this.loadedConfig.set(parseAppConfig(rawConfig));
  }
}

/** Verifica que estén todas las claves obligatorias con su tipo; nombra la clave que falla. */
export function parseAppConfig(rawConfig: unknown): AppConfig {
  if (typeof rawConfig !== 'object' || rawConfig === null) {
    throw new Error('AppConfigService: config.json no contiene un objeto JSON.');
  }
  const values = rawConfig as Record<string, unknown>;

  return {
    apiBaseUrl: readText(values, 'apiBaseUrl'),
    apiVersion: readText(values, 'apiVersion'),
    defaultLanguage: readLanguage(values, 'defaultLanguage'),
    supportedLanguages: readLanguageList(values, 'supportedLanguages'),
    dateFormat: readText(values, 'dateFormat'),
    timeZone: readText(values, 'timeZone'),
    toastDurationMs: readPositiveNumber(values, 'toastDurationMs'),
    maxUploadSizeMb: readPositiveNumber(values, 'maxUploadSizeMb'),
  };
}

function invalidKeyError(key: keyof AppConfig, expected: string): Error {
  return new Error(`AppConfigService: falta la clave "${key}" o no es ${expected} en config.json.`);
}

function readText(values: Record<string, unknown>, key: keyof AppConfig): string {
  const value = values[key];
  if (typeof value !== 'string' || value.trim() === '') {
    throw invalidKeyError(key, 'un texto');
  }
  return value;
}

function readPositiveNumber(values: Record<string, unknown>, key: keyof AppConfig): number {
  const value = values[key];
  if (typeof value !== 'number' || !Number.isFinite(value) || value <= 0) {
    throw invalidKeyError(key, 'un número mayor que cero');
  }
  return value;
}

function isSupportedLanguage(value: unknown): value is SupportedLanguage {
  return SUPPORTED_LANGUAGES.includes(value as SupportedLanguage);
}

function readLanguage(values: Record<string, unknown>, key: keyof AppConfig): SupportedLanguage {
  const value = values[key];
  if (!isSupportedLanguage(value)) {
    throw invalidKeyError(key, `uno de ${SUPPORTED_LANGUAGES.join(', ')}`);
  }
  return value;
}

function readLanguageList(
  values: Record<string, unknown>,
  key: keyof AppConfig,
): SupportedLanguage[] {
  const value = values[key];
  if (!Array.isArray(value) || value.length === 0 || !value.every(isSupportedLanguage)) {
    throw invalidKeyError(key, `una lista de ${SUPPORTED_LANGUAGES.join(', ')}`);
  }
  return value;
}
