import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Translation, TranslocoLoader } from '@jsverse/transloco';
import { Observable } from 'rxjs';
import { SIN_AVISO_DE_ERROR } from '../errores/contexto-errores';

/** Descarga public/i18n/{idioma}.json, relativo a la URL base de la aplicación. */
@Injectable({ providedIn: 'root' })
export class TranslocoHttpLoader implements TranslocoLoader {
  private readonly http = inject(HttpClient);

  getTranslation(language: string): Observable<Translation> {
    const url = new URL(`i18n/${language}.json`, document.baseURI).toString();
    // Si fallara la carga no habría textos con qué avisar: el error queda en la consola.
    return this.http.get<Translation>(url, {
      context: new HttpContext().set(SIN_AVISO_DE_ERROR, true),
    });
  }
}
