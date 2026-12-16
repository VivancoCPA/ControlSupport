import { EnvironmentProviders, inject, isDevMode, makeEnvironmentProviders } from '@angular/core';
import { TRANSLOCO_CONFIG, provideTransloco, translocoConfig } from '@jsverse/transloco';
import { AppConfigService } from '../config/app-config.service';
import { TranslocoHttpLoader } from './transloco-loader';

/**
 * Transloco con los idiomas de config.json. La configuración se lee al crear TranslocoService,
 * que ocurre después de cargar config.json (ver el initializer de app.config.ts).
 */
export function provideIdioma(): EnvironmentProviders {
  return makeEnvironmentProviders([
    // config vacía: la reemplaza el TRANSLOCO_CONFIG de abajo (el último provider del token gana).
    provideTransloco({ config: {}, loader: TranslocoHttpLoader }),
    {
      provide: TRANSLOCO_CONFIG,
      useFactory: () => {
        const config = inject(AppConfigService).value;
        return translocoConfig({
          availableLangs: config.supportedLanguages,
          defaultLang: config.defaultLanguage,
          reRenderOnLangChange: true,
          prodMode: !isDevMode(),
          missingHandler: { logMissingKey: isDevMode() },
        });
      },
    },
  ]);
}
