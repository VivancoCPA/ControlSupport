import { ChangeDetectionStrategy, Component } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';

/** Página de bienvenida. Más adelante mostrará el dashboard. */
@Component({
  selector: 'app-inicio-page',
  imports: [TranslocoPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1 class="text-2xl font-normal text-foreground">{{ 'inicio.title' | transloco }}</h1>
    <p class="mt-1 text-muted-foreground">{{ 'inicio.subtitle' | transloco }}</p>
  `,
})
export class InicioPage {}
