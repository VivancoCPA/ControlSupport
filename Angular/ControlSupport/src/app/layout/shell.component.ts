import { ChangeDetectionStrategy, Component, viewChild } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { HlmSheet, HlmSheetImports } from '@spartan-ng/helm/sheet';
import { BarraSuperiorComponent } from './barra-superior.component';
import { MenuLateralComponent } from './menu-lateral.component';
import { NAVIGATION_ENTRIES } from './navegacion';

/**
 * Shell de la aplicación (RNF-04): barra superior, menú lateral visible desde md (768 px) y, en móvil,
 * el mismo menú dentro de un panel deslizable que se cierra al navegar.
 */
@Component({
  selector: 'app-shell',
  imports: [
    RouterOutlet,
    TranslocoPipe,
    HlmSheetImports,
    BarraSuperiorComponent,
    MenuLateralComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex h-dvh flex-col">
      <app-barra-superior (menuRequested)="openMobileMenu()" />
      <div class="flex min-h-0 flex-1">
        <aside class="hidden w-60 shrink-0 overflow-y-auto border-r border-border p-3 md:block">
          <app-menu-lateral [entries]="entries" />
        </aside>
        <main class="min-w-0 flex-1 overflow-y-auto p-6">
          <router-outlet />
        </main>
      </div>
    </div>

    <hlm-sheet side="left">
      <hlm-sheet-content
        *hlmSheetPortal="let ctx"
        class="w-72 p-3 pt-14"
        [closeLabel]="'layout.closeMenu' | transloco"
      >
        <h2 hlmSheetTitle class="sr-only">{{ 'layout.navigation' | transloco }}</h2>
        <app-menu-lateral [entries]="entries" (navigated)="closeMobileMenu()" />
      </hlm-sheet-content>
    </hlm-sheet>
  `,
})
export class ShellComponent {
  protected readonly entries = NAVIGATION_ENTRIES;
  private readonly mobileMenu = viewChild.required(HlmSheet);

  protected openMobileMenu(): void {
    this.mobileMenu().open();
  }

  protected closeMobileMenu(): void {
    this.mobileMenu().close();
  }
}
