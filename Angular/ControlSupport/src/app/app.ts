import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { HlmToaster } from '@spartan-ng/helm/sonner';
import { ThemeService } from './core/tema/tema.service';

@Component({
  imports: [RouterOutlet, HlmToaster],
  selector: 'app-root',
  templateUrl: './app.html',
})
export class App {
  /** Crea ThemeService al arrancar (aplica el tema y sigue al sistema) y da el tema a los avisos. */
  protected readonly themeService = inject(ThemeService);
}
