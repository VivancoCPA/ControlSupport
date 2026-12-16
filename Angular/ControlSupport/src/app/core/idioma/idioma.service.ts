import { DOCUMENT, Injectable, computed, inject, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { AppConfigService, SupportedLanguage } from '../config/app-config.service';
import { readLocalPreference, saveLocalPreference } from '../preferencias/preferencias-locales';

/** Clave de localStorage con el idioma elegido (GUIA_FRONTEND §4). */
export const LANGUAGE_STORAGE_KEY = 'inv.lang';

/**
 * Idioma activo de la interfaz: lo elige al arrancar (guardado o por defecto), lo cambia sin recargar,
 * lo persiste en el navegador y mantiene <html lang> al día. Las pantallas cambian el idioma con
 * PreferenciasUsuarioService, que además lo guarda en el perfil si hay sesión.
 */
@Injectable({ providedIn: 'root' })
export class LanguageService {
  private readonly transloco = inject(TranslocoService);
  private readonly appConfig = inject(AppConfigService);
  private readonly document = inject(DOCUMENT);
  private readonly currentLanguage = signal<SupportedLanguage>(
    this.appConfig.value.defaultLanguage,
  );

  readonly activeLanguage = this.currentLanguage.asReadonly();
  readonly supportedLanguages = computed(() => this.appConfig.value.supportedLanguages);

  /** Elige el idioma inicial y precarga sus textos para que la primera pantalla no muestre claves. */
  async initialize(): Promise<void> {
    await this.applyLanguage(this.getInitialLanguage());
  }

  async setLanguage(language: SupportedLanguage): Promise<void> {
    await this.applyLanguage(language);
    saveLocalPreference(LANGUAGE_STORAGE_KEY, language);
  }

  private getInitialLanguage(): SupportedLanguage {
    const savedLanguage = readLocalPreference(LANGUAGE_STORAGE_KEY);
    const supported = this.appConfig.value.supportedLanguages;
    const savedIsSupported = supported.some((language) => language === savedLanguage);
    return savedIsSupported
      ? (savedLanguage as SupportedLanguage)
      : this.appConfig.value.defaultLanguage;
  }

  private async applyLanguage(language: SupportedLanguage): Promise<void> {
    await firstValueFrom(this.transloco.load(language));
    this.transloco.setActiveLang(language);
    this.document.documentElement.lang = language;
    this.currentLanguage.set(language);
  }
}
