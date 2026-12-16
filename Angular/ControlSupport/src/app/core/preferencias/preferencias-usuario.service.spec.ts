import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SONNER_TOAST } from '../avisos/toast.service';
import { Session } from '../auth/auth.api';
import { provideTestSession, testSession } from '../auth/auth.testing';
import { provideTestAppConfig } from '../config/app-config.testing';
import { erroresApiInterceptor } from '../errores/errores-api.interceptor';
import { LANGUAGE_STORAGE_KEY, LanguageService } from '../idioma/idioma.service';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { THEME_STORAGE_KEY, ThemeService } from '../tema/tema.service';
import { PreferenciasUsuarioService } from './preferencias-usuario.service';

const PREFERENCES_URL = 'http://localhost:5043/api/v1/perfil/preferencias';

async function setup(session: Session | null) {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideTestAppConfig(),
      provideTestTransloco({ es: {}, en: {} }),
      provideHttpClient(withInterceptors([erroresApiInterceptor])),
      provideHttpClientTesting(),
      provideTestSession(session),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  await TestBed.inject(ApplicationInitStatus).donePromise;
  return {
    preferencias: TestBed.inject(PreferenciasUsuarioService),
    themeService: TestBed.inject(ThemeService),
    languageService: TestBed.inject(LanguageService),
    httpTesting: TestBed.inject(HttpTestingController),
    sonnerToast,
  };
}

describe('PreferenciasUsuarioService', () => {
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    localStorage.clear();
  });

  it('sin sesión, cambiar el tema solo lo guarda en el navegador', async () => {
    const { preferencias, httpTesting } = await setup(null);

    preferencias.setTheme('dark');

    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
    httpTesting.expectNone(PREFERENCES_URL);
  });

  it('con sesión, cambiar el tema también lo guarda en el perfil con el idioma', async () => {
    const { preferencias, httpTesting } = await setup(testSession());

    preferencias.setTheme('dark');

    const request = httpTesting.expectOne(PREFERENCES_URL);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ tema: 'DARK', idioma: 'es' });
    request.flush(null);
  });

  it('applyProfile aplica el tema y el idioma del perfil y los guarda en el navegador', async () => {
    const { preferencias, themeService, languageService, httpTesting } = await setup(testSession());

    await preferencias.applyProfile({ tema: 'DARK', idioma: 'en' });

    expect(themeService.preference()).toBe('dark');
    expect(languageService.activeLanguage()).toBe('en');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
    expect(localStorage.getItem(LANGUAGE_STORAGE_KEY)).toBe('en');
    httpTesting.expectNone(PREFERENCES_URL);
  });

  it('un idioma del perfil no admitido se ignora', async () => {
    const { preferencias, languageService } = await setup(testSession());

    await preferencias.applyProfile({ tema: 'SYSTEM', idioma: 'fr' });

    expect(languageService.activeLanguage()).toBe('es');
  });

  it('si el perfil no se puede guardar, el tema elegido se mantiene y se avisa', async () => {
    const { preferencias, themeService, httpTesting, sonnerToast } = await setup(testSession());

    preferencias.setTheme('dark');
    httpTesting
      .expectOne(PREFERENCES_URL)
      .flush({ status: 500, code: 'ERROR_INTERNO' }, { status: 500, statusText: 'Error' });

    expect(themeService.preference()).toBe('dark');
    expect(sonnerToast.error).toHaveBeenCalled();
  });
});
