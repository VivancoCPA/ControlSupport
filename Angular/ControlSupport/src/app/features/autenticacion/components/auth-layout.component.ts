import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideLanguages } from '@ng-icons/lucide';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmDropdownMenuImports } from '@spartan-ng/helm/dropdown-menu';
import { SupportedLanguage } from '../../../core/config/app-config.service';
import { LanguageService } from '../../../core/idioma/idioma.service';
import { PreferenciasUsuarioService } from '../../../core/preferencias/preferencias-usuario.service';

/** Marco de las pantallas de sesión: nombre de la aplicación, selector de idioma y tarjeta centrada. */
@Component({
  selector: 'app-auth-layout',
  imports: [TranslocoPipe, NgIcon, HlmButton, HlmDropdownMenuImports],
  viewProviders: [provideIcons({ lucideLanguages })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div class="flex min-h-dvh flex-col items-center justify-center bg-muted px-4 py-8">
      <div class="mb-4 flex w-full max-w-sm items-center justify-between gap-2">
        <span class="text-base font-medium text-foreground">{{
          'common.appName' | transloco
        }}</span>
        <button
          hlmBtn
          type="button"
          variant="ghost"
          [hlmDropdownMenuTrigger]="languageMenu"
          align="end"
          [attr.aria-label]="'language.label' | transloco"
        >
          <ng-icon name="lucideLanguages" class="text-base" />
          {{ 'language.' + languageService.activeLanguage() | transloco }}
        </button>
        <ng-template #languageMenu>
          <hlm-dropdown-menu class="w-44">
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
      </div>
      <main
        class="w-full max-w-sm rounded-xl border border-border bg-card p-6 text-card-foreground shadow-sm"
      >
        <ng-content />
      </main>
    </div>
  `,
})
export class AuthLayoutComponent {
  protected readonly languageService = inject(LanguageService);
  private readonly preferencias = inject(PreferenciasUsuarioService);

  protected selectLanguage(language: SupportedLanguage): void {
    void this.preferencias.setLanguage(language);
  }
}
