import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { provideTestAppConfig } from '../config/app-config.testing';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { Session } from './auth.api';
import { safeReturnUrl } from './auth.guards';
import { provideTestSession, testSession } from './auth.testing';

async function setup(session: Session | null) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes),
      provideTestAppConfig(),
      provideTestTransloco({ es: {}, en: {} }),
      provideHttpClient(),
      provideHttpClientTesting(),
      provideTestSession(session),
    ],
  });
  return { harness: await RouterTestingHarness.create(), router: TestBed.inject(Router) };
}

describe('authGuard e invitadoGuard', () => {
  it('sin sesión, /inicio lleva al login con returnUrl', async () => {
    const { harness, router } = await setup(null);

    await harness.navigateByUrl('/inicio');

    expect(router.url).toBe('/login?returnUrl=%2Finicio');
  });

  it('sin sesión, la elección de contexto también exige sesión', async () => {
    const { harness, router } = await setup(null);

    await harness.navigateByUrl('/contexto');

    expect(router.url).toBe('/login?returnUrl=%2Fcontexto');
  });

  it('con sesión, /login lleva al inicio', async () => {
    const { harness, router } = await setup(testSession());

    await harness.navigateByUrl('/login');

    expect(router.url).toBe('/inicio');
  });
});

describe('safeReturnUrl', () => {
  it.each(['/inicio', '/inventario?pagina=2', '/a/b#c'])('acepta la ruta interna %s', (url) => {
    expect(safeReturnUrl(url)).toBe(url);
  });

  it.each([
    '//malicioso.test',
    '/\\malicioso.test',
    'https://malicioso.test',
    'javascript:alert(1)',
    '',
    null,
    undefined,
  ])('ignora %s y vuelve al inicio', (url) => {
    expect(safeReturnUrl(url)).toBe('/inicio');
  });
});
