import { TestBed } from '@angular/core/testing';
import { TRANSLOCO_LOADER, Translation, TranslocoService } from '@jsverse/transloco';
import { Observable, of } from 'rxjs';
import { provideTestAppConfig } from '../config/app-config.testing';
import { provideIdioma } from './provide-idioma';
import { LANGUAGE_STORAGE_KEY, LanguageService } from './idioma.service';

class FakeLoader {
  getTranslation(language: string): Observable<Translation> {
    return of({ saludo: language === 'es' ? 'Hola' : 'Hello' });
  }
}

function setup(): { service: LanguageService; transloco: TranslocoService } {
  TestBed.configureTestingModule({
    providers: [
      provideTestAppConfig({ defaultLanguage: 'es', supportedLanguages: ['es', 'en'] }),
      provideIdioma(),
      { provide: TRANSLOCO_LOADER, useClass: FakeLoader },
    ],
  });
  return { service: TestBed.inject(LanguageService), transloco: TestBed.inject(TranslocoService) };
}

describe('LanguageService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.lang = '';
  });

  it('sin idioma guardado usa el idioma por defecto de la configuración', async () => {
    const { service, transloco } = setup();

    await service.initialize();

    expect(service.activeLanguage()).toBe('es');
    expect(transloco.getActiveLang()).toBe('es');
    expect(transloco.translate('saludo')).toBe('Hola');
    expect(document.documentElement.lang).toBe('es');
  });

  it('con "en" guardado arranca en inglés', async () => {
    localStorage.setItem(LANGUAGE_STORAGE_KEY, 'en');
    const { service, transloco } = setup();

    await service.initialize();

    expect(service.activeLanguage()).toBe('en');
    expect(transloco.translate('saludo')).toBe('Hello');
  });

  it('ignora un idioma guardado que la configuración no admite', async () => {
    localStorage.setItem(LANGUAGE_STORAGE_KEY, 'fr');
    const { service } = setup();

    await service.initialize();

    expect(service.activeLanguage()).toBe('es');
  });

  it('setLanguage cambia el idioma activo, lo guarda y actualiza <html lang>', async () => {
    const { service, transloco } = setup();
    await service.initialize();

    await service.setLanguage('en');

    expect(service.activeLanguage()).toBe('en');
    expect(transloco.translate('saludo')).toBe('Hello');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('en');
    expect(document.documentElement.lang).toBe('en');
  });
});
