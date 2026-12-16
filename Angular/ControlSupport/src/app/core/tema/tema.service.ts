import { DOCUMENT, DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';
import { readLocalPreference, saveLocalPreference } from '../preferencias/preferencias-locales';

export type ThemePreference = 'system' | 'light' | 'dark';
export type ResolvedTheme = 'light' | 'dark';

/**
 * Clave de localStorage con el tema elegido. El script en línea de src/index.html usa la misma clave
 * y la misma regla para aplicar el tema antes de que arranque Angular (sin destello).
 */
export const THEME_STORAGE_KEY = 'inv.theme';

const THEME_PREFERENCES: readonly ThemePreference[] = ['system', 'light', 'dark'];
const DARK_COLOR_SCHEME_QUERY = '(prefers-color-scheme: dark)';

function isThemePreference(value: unknown): value is ThemePreference {
  return THEME_PREFERENCES.includes(value as ThemePreference);
}

/**
 * Tema de la interfaz: Sistema (por defecto), Claro u Oscuro. Con Sistema sigue al sistema operativo
 * en vivo. Aplica la clase "dark" en <html> y persiste la elección en el navegador. Las pantallas cambian
 * el tema con PreferenciasUsuarioService, que además lo guarda en el perfil si hay sesión.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly systemDarkQuery =
    this.document.defaultView?.matchMedia?.(DARK_COLOR_SCHEME_QUERY);
  private readonly systemPrefersDark = signal(this.systemDarkQuery?.matches ?? false);
  private readonly currentPreference = signal<ThemePreference>(this.getSavedPreference());

  readonly preference = this.currentPreference.asReadonly();
  readonly resolvedTheme = computed<ResolvedTheme>(() => {
    const preference = this.currentPreference();
    if (preference === 'system') {
      return this.systemPrefersDark() ? 'dark' : 'light';
    }
    return preference;
  });

  constructor() {
    const updateSystemPreference = (event: MediaQueryListEvent) =>
      this.systemPrefersDark.set(event.matches);
    this.systemDarkQuery?.addEventListener('change', updateSystemPreference);
    inject(DestroyRef).onDestroy(() =>
      this.systemDarkQuery?.removeEventListener('change', updateSystemPreference),
    );

    effect(() => this.applyTheme(this.resolvedTheme()));
  }

  setPreference(preference: ThemePreference): void {
    this.currentPreference.set(preference);
    saveLocalPreference(THEME_STORAGE_KEY, preference);
  }

  private getSavedPreference(): ThemePreference {
    const savedPreference = readLocalPreference(THEME_STORAGE_KEY);
    return isThemePreference(savedPreference) ? savedPreference : 'system';
  }

  private applyTheme(theme: ResolvedTheme): void {
    const root = this.document.documentElement;
    root.classList.toggle('dark', theme === 'dark');
    root.style.colorScheme = theme;
  }
}
