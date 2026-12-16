import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { AuthStore } from '../core/auth/auth.store';
import { NAVIGATION_ICONS, NavigationEntry } from './navegacion';

/**
 * Lista de navegación: la misma en el escritorio y en el panel móvil. Oculta las entradas cuyo permiso no
 * tiene el contexto activo; al cambiar de contexto se actualiza sola (design D10).
 */
@Component({
  selector: 'app-menu-lateral',
  imports: [RouterLink, RouterLinkActive, TranslocoPipe, NgIcon],
  viewProviders: [provideIcons(NAVIGATION_ICONS)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav [attr.aria-label]="'layout.navigation' | transloco">
      <ul class="flex flex-col gap-1">
        @for (entry of visibleEntries(); track entry.route) {
          <li>
            <a
              class="flex h-11 items-center gap-3 rounded-lg px-3 text-body transition-colors hover:bg-muted"
              [routerLink]="entry.route"
              routerLinkActive="bg-accent text-accent-foreground font-medium"
              ariaCurrentWhenActive="page"
              (click)="navigated.emit()"
            >
              <ng-icon [name]="entry.icon" class="text-base" />
              {{ entry.labelKey | transloco }}
            </a>
          </li>
        }
      </ul>
    </nav>
  `,
})
export class MenuLateralComponent {
  readonly entries = input.required<readonly NavigationEntry[]>();
  private readonly authStore = inject(AuthStore);
  protected readonly visibleEntries = computed(() =>
    this.entries().filter((entry) => !entry.permiso || this.authStore.hasPermission(entry.permiso)),
  );
  /** Se emite al elegir una entrada (el panel móvil se cierra). */
  readonly navigated = output();
}
