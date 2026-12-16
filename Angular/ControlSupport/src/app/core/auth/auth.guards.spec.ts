import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { provideTestAppConfig } from '../config/app-config.testing';
import { SONNER_TOAST } from '../avisos/toast.service';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { Session } from './auth.api';
import { permisoGuard, safeReturnUrl } from './auth.guards';
import { AuthStore } from './auth.store';
import {
  provideTestSession,
  testContext,
  testSession,
  testSessionWithPermissions,
} from './auth.testing';
import { PERMISOS } from './permisos';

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

@Component({ template: 'Protegida' })
class ProtectedPage {}

@Component({ template: 'Inicio' })
class HomePage {}

async function setupPermissionRoute(session: Session) {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([
        { path: 'inicio', component: HomePage },
        {
          path: 'protegida',
          canMatch: [permisoGuard(PERMISOS.AUDITORIA_LEER)],
          component: ProtectedPage,
        },
      ]),
      provideTestAppConfig(),
      provideTestTransloco({ es: { 'acceso.denegado': 'No tienes acceso' }, en: {} }),
      provideHttpClient(),
      provideHttpClientTesting(),
      provideTestSession(session),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  return {
    harness: await RouterTestingHarness.create(),
    router: TestBed.inject(Router),
    store: TestBed.inject(AuthStore),
    sonnerToast,
  };
}

describe('permisoGuard', () => {
  it('con el permiso deja pasar', async () => {
    const { harness, router, sonnerToast } = await setupPermissionRoute(
      testSessionWithPermissions([PERMISOS.AUDITORIA_LEER]),
    );

    await harness.navigateByUrl('/protegida');

    expect(router.url).toBe('/protegida');
    expect(harness.routeNativeElement?.textContent).toContain('Protegida');
    expect(sonnerToast.warning).not.toHaveBeenCalled();
  });

  it('sin el permiso lleva al inicio y avisa', async () => {
    const { harness, router, sonnerToast } = await setupPermissionRoute(
      testSessionWithPermissions(['CATALOGO_LEER']),
    );

    await harness.navigateByUrl('/protegida');

    expect(router.url).toBe('/inicio');
    expect(sonnerToast.warning).toHaveBeenCalledWith('No tienes acceso', expect.anything());
  });

  it('tras cambiar a un contexto sin el permiso, volver a la ruta lleva al inicio', async () => {
    const admin = testContext({
      empresaId: 'empresa-a',
      locationId: 'sede-a',
      roles: ['ADMIN_SISTEMA'],
      permisos: [PERMISOS.AUDITORIA_LEER],
    });
    const solicitante = testContext({
      empresaId: 'empresa-b',
      locationId: 'sede-b',
      roles: ['SOLICITANTE'],
      permisos: ['CATALOGO_LEER'],
    });
    const { harness, router, store } = await setupPermissionRoute(
      testSession({ contexto: admin, contextos: [admin, solicitante] }),
    );
    await harness.navigateByUrl('/protegida');
    expect(router.url).toBe('/protegida');

    // Como en la app: el cambio de contexto sale de la ruta (pasa por /contexto) y luego se vuelve a ella.
    await store.changeContext('empresa-b', 'sede-b');
    await harness.navigateByUrl('/inicio');
    await harness.navigateByUrl('/protegida');

    expect(store.hasPermission(PERMISOS.AUDITORIA_LEER)).toBe(false);
    expect(router.url).toBe('/inicio');
  });
});
