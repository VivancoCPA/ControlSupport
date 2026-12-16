import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { buildApiUrl } from '../api/api-url';
import { components } from '../api/api-types';
import { AuthStore } from '../auth/auth.store';
import { AppConfigService, SupportedLanguage } from '../config/app-config.service';
import { LanguageService } from '../idioma/idioma.service';
import { ThemePreference, ThemeService } from '../tema/tema.service';

type ProfilePreferences = components['schemas']['PreferenciasSesion'];

const THEME_FROM_PROFILE: Record<string, ThemePreference> = {
  SYSTEM: 'system',
  LIGHT: 'light',
  DARK: 'dark',
};

/**
 * Tema e idioma del usuario (RF-UX-01; design D14). Siempre se guardan en el navegador (para la pantalla
 * de login y el arranque sin destello) y, con sesión, también en el perfil: así se restauran en otro equipo.
 */
@Injectable({ providedIn: 'root' })
export class PreferenciasUsuarioService {
  private readonly http = inject(HttpClient);
  private readonly appConfig = inject(AppConfigService);
  private readonly authStore = inject(AuthStore);
  private readonly themeService = inject(ThemeService);
  private readonly languageService = inject(LanguageService);

  setTheme(preference: ThemePreference): void {
    this.themeService.setPreference(preference);
    this.saveToProfile();
  }

  async setLanguage(language: SupportedLanguage): Promise<void> {
    await this.languageService.setLanguage(language);
    this.saveToProfile();
  }

  /** Aplica las preferencias del perfil al iniciar sesión, sin recargar. Ignora valores no admitidos. */
  async applyProfile(preferences: ProfilePreferences): Promise<void> {
    const theme = THEME_FROM_PROFILE[preferences.tema];
    if (theme) {
      this.themeService.setPreference(theme);
    }
    const language = this.languageService
      .supportedLanguages()
      .find((supported) => supported === preferences.idioma);
    if (language) {
      await this.languageService.setLanguage(language);
    }
  }

  /** Si falla, el interceptor de errores avisa y la elección local se mantiene. */
  private saveToProfile(): void {
    if (!this.authStore.isAuthenticated()) {
      return;
    }
    const body: components['schemas']['GuardarPreferenciasRequest'] = {
      tema: this.themeService.preference().toUpperCase(),
      idioma: this.languageService.activeLanguage(),
    };
    this.http
      .put(buildApiUrl(this.appConfig.value, 'perfil/preferencias'), body)
      .subscribe({ error: () => undefined });
  }
}
