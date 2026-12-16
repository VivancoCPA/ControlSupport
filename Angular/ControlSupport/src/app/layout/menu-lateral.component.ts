import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { NAVIGATION_ICONS, NavigationEntry } from './navegacion';

/** Lista de navegación (presentacional): la misma en el escritorio y en el panel móvil. */
@Component({
  selector: 'app-menu-lateral',
  imports: [RouterLink, RouterLinkActive, TranslocoPipe, NgIcon],
  viewProviders: [provideIcons(NAVIGATION_ICONS)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <nav [attr.aria-label]="'layout.navigation' | transloco">
      <ul class="flex flex-col gap-1">
        @for (entry of entries(); track entry.route) {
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
  /** Se emite al elegir una entrada (el panel móvil se cierra). */
  readonly navigated = output();
}
