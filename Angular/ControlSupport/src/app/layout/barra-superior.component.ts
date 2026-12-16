import { ChangeDetectionStrategy, Component, computed, inject, output } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { NgIcon, provideIcons } from '@ng-icons/core';
import {
  lucideArrowLeftRight,
  lucideCircleUser,
  lucideLanguages,
  lucideLogOut,
  lucideMenu,
} from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { AuthStore } from '../core/auth/auth.store';
import { SupportedLanguage } from '../core/config/app-config.service';
import { LanguageService } from '../core/idioma/idioma.service';
import { PreferenciasUsuarioService } from '../core/preferencias/preferencias-usuario.service';
import { ThemePreference, ThemeService } from '../core/tema/tema.service';

/**
 * Barra superior: botón del menú (solo en móvil), nombre de la aplicación, empresa y sede activas,
 * selector de idioma y menú de usuario (nombre, tema, cambiar contexto y cerrar sesión).
 */
@Component({
  selector: 'app-barra-superior',
  imports: [RouterLink, TranslocoPipe, NgIcon, HlmButton, HlmDropdownMenuImports],
  viewProviders: [
    provideIcons({
      lucideMenu,
      lucideLanguages,
      lucideCircleUser,
      lucideArrowLeftRight,
      lucideLogOut,
    }),
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <header class="flex h-14 items-center gap-2 border-b border-border bg-background px-3 md:px-6">
      <button
        hlmBtn
        type="button"
        variant="ghost"
        size="icon"
        class="md:hidden"
        [attr.aria-label]="'layout.openMenu' | transloco"
        (click)="menuRequested.emit()"
      >
        <ng-icon name="lucideMenu" class="text-lg" />
      </button>
      <span class="hidden shrink-0 text-base font-medium text-foreground sm:inline">{{
        'common.appName' | transloco
      }}</span>
      @if (contextLabel(); as label) {
        <span
          class="min-w-0 truncate text-sm text-muted-foreground sm:border-l sm:border-border sm:ps-3"
          data-testid="active-context"
          [title]="label"
          >{{ label }}</span
        >
      }

      <div class="ms-auto flex shrink-0 items-center gap-1">
        <button
          hlmBtn
          type="button"
          variant="ghost"
          [hlmDropdownMenuTrigger]="languageMenu"
          align="end"
          [attr.aria-label]="'language.label' | transloco"
        >
          <ng-icon name="lucideLanguages" class="text-base" />
          <span class="hidden sm:inline">{{
            'language.' + languageService.activeLanguage() | transloco
          }}</span>
        </button>
        <ng-template #languageMenu>
          <hlm-dropdown-menu class="w-44">
            <hlm-dropdown-menu-label>{{ 'language.label' | transloco }}</hlm-dropdown-menu-label>
            <hlm-dropdown-menu-group>
              @for (language of languageService.supportedLanguages(); track language) {
                <button
                  hlmDropdownMenuRadio
                  [keepOpen]="false"
                  [checked]="language === languageService.activeLanguage()"
                  (triggered)="selectLanguage(language)"
                >
                  <hlm-dropdown-menu-radio-indicator />
                  {{ 'language.' + language | transloco }}
                </button>
              }
            </hlm-dropdown-menu-group>
          </hlm-dropdown-menu>
        </ng-template>

        <button
          hlmBtn
          type="button"
          variant="ghost"
          size="icon"
          [hlmDropdownMenuTrigger]="userMenu"
          align="end"
          [attr.aria-label]="'layout.userMenu' | transloco"
        >
          <ng-icon name="lucideCircleUser" class="text-lg" />
        </button>
        <ng-template #userMenu>
          <hlm-dropdown-menu class="w-56">
            @if (authStore.user(); as user) {
              <hlm-dropdown-menu-label>
                <span class="block truncate text-foreground">{{ user.nombreCompleto }}</span>
                <span class="block truncate text-xs font-normal text-muted-foreground">{{
                  user.email
                }}</span>
              </hlm-dropdown-menu-label>
              <hlm-dropdown-menu-separator />
            }
            <hlm-dropdown-menu-label>{{ 'theme.label' | transloco }}</hlm-dropdown-menu-label>
            <hlm-dropdown-menu-group>
              @for (preference of themePreferences; track preference) {
                <button
                  hlmDropdownMenuRadio
                  [keepOpen]="false"
                  [checked]="preference === themeService.preference()"
                  (triggered)="preferencias.setTheme(preference)"
                >
                  <hlm-dropdown-menu-radio-indicator />
                  {{ 'theme.' + preference | transloco }}
                </button>
              }
            </hlm-dropdown-menu-group>
            <hlm-dropdown-menu-separator />
            <hlm-dropdown-menu-group>
              @if (authStore.hasManyContexts()) {
                <a hlmDropdownMenuItem routerLink="/contexto" data-testid="change-context">
                  <ng-icon name="lucideArrowLeftRight" />
                  {{ 'layout.changeContext' | transloco }}
                </a>
              }
              <button hlmDropdownMenuItem data-testid="logout" (triggered)="logout()">
                <ng-icon name="lucideLogOut" />
                {{ 'layout.logout' | transloco }}
              </button>
            </hlm-dropdown-menu-group>
          </hlm-dropdown-menu>
        </ng-template>
      </div>
    </header>
  `,
})
export class BarraSuperiorComponent {
  protected readonly languageService = inject(LanguageService);
  protected readonly themeService = inject(ThemeService);
  protected readonly preferencias = inject(PreferenciasUsuarioService);
  protected readonly authStore = inject(AuthStore);
  private readonly router = inject(Router);
  protected readonly themePreferences: readonly ThemePreference[] = ['system', 'light', 'dark'];

  /** "Empresa · Sede" del contexto activo. */
  protected readonly contextLabel = computed(() => {
    const context = this.authStore.activeContext();
    return context ? `${context.empresaNombre} · ${context.locationNombre}` : null;
  });

  /** Se emite al tocar el botón del menú en móvil. */
  readonly menuRequested = output();

  protected selectLanguage(language: SupportedLanguage): void {
    void this.preferencias.setLanguage(language);
  }

  /** Cierra la sesión (aunque la API no responda) y vuelve al login. */
  protected async logout(): Promise<void> {
    await this.authStore.logout();
    await this.router.navigateByUrl('/login');
  }
}
