import { EnvironmentProviders, inject, provideAppInitializer } from '@angular/core';
import { Translation, TranslocoService, provideTransloco } from '@jsverse/transloco';
import { Observable, forkJoin, of } from 'rxjs';

/**
 * Transloco para pruebas unitarias: traducciones en memoria, precargadas al iniciar TestBed,
 * con "es" como idioma activo.
 */
export function provideTestTransloco(
  translations: Record<string, Translation>,
): EnvironmentProviders[] {
  class InMemoryLoader {
    getTranslation(language: string): Observable<Translation> {
      return of(translations[language] ?? {});
    }
  }
  return [
    ...provideTransloco({
      config: {
        availableLangs: Object.keys(translations),
        defaultLang: 'es',
        reRenderOnLangChange: true,
        prodMode: true,
        missingHandler: { logMissingKey: false },
      },
      loader: InMemoryLoader,
    }),
    provideAppInitializer(() => {
      const transloco = inject(TranslocoService);
      return forkJoin(Object.keys(translations).map((language) => transloco.load(language)));
    }),
  ];
}
