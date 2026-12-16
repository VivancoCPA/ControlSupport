import { EnvironmentProviders, Provider, inject, provideAppInitializer } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { AuthApi, Session, SessionContext } from './auth.api';
import { AuthStore } from './auth.store';

export const TEST_CONTEXT: SessionContext = {
  empresaId: 'empresa-1',
  empresaNombre: 'Minera Norte',
  locationId: 'sede-1',
  locationNombre: 'Planta Callao',
  roles: ['ANALISTA_IT'],
  permisos: ['CATALOGO_LEER', 'INCIDENCIAS_GESTIONAR'],
};

/** Contexto de pruebas con otros roles o permisos (por ejemplo, un Admin con AUDITORIA_LEER). */
export function testContext(overrides: Partial<SessionContext> = {}): SessionContext {
  return { ...TEST_CONTEXT, ...overrides };
}

/** Sesión de pruebas con un solo contexto que tiene esos permisos. */
export function testSessionWithPermissions(permisos: string[]): Session {
  const contexto = testContext({ permisos });
  return testSession({ contexto, contextos: [contexto] });
}

/** Sesión de pruebas (un solo contexto salvo que se indique otro). */
export function testSession(overrides: Partial<Session> = {}): Session {
  return {
    accessToken: 'token-de-prueba',
    expiraEn: '2026-12-15T15:15:00Z',
    usuario: { id: 'usuario-1', nombreCompleto: 'Ana Pérez', email: 'ana@empresa.pe' },
    contexto: TEST_CONTEXT,
    contextos: [TEST_CONTEXT],
    requiereSeleccionContexto: false,
    preferencias: { tema: 'SYSTEM', idioma: 'es' },
    ...overrides,
  };
}

/** AuthApi falso: refresh devuelve la sesión indicada, o 401 si es null. */
export function fakeAuthApi(session: Session | null) {
  const unauthorized = () =>
    throwError(() => new HttpErrorResponse({ status: 401, statusText: 'Unauthorized' }));
  return {
    login: vi.fn(() => (session ? of(session) : unauthorized())),
    refresh: vi.fn(() => (session ? of(session) : unauthorized())),
    logout: vi.fn(() => of(null)),
    changeContext: vi.fn((empresaId: string, locationId: string) => {
      const base = session ?? testSession();
      const contexto =
        base.contextos.find(
          (context) => context.empresaId === empresaId && context.locationId === locationId,
        ) ?? base.contexto;
      return of({ ...base, contexto });
    }),
  };
}

/** Arranca las pruebas con esa sesión ya restaurada (o sin sesión con null), sin HTTP. */
export function provideTestSession(
  session: Session | null = testSession(),
): (Provider | EnvironmentProviders)[] {
  return [
    { provide: AuthApi, useValue: fakeAuthApi(session) },
    provideAppInitializer(() => inject(AuthStore).restoreSession()),
  ];
}
