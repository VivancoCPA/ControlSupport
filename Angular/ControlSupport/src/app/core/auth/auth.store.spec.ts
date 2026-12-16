import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SONNER_TOAST } from '../avisos/toast.service';
import { provideTestAppConfig } from '../config/app-config.testing';
import { erroresApiInterceptor } from '../errores/errores-api.interceptor';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { authInterceptor } from './auth.interceptor';
import { AuthStore } from './auth.store';
import { testSession } from './auth.testing';

const AUTH_URL = 'http://localhost:5043/api/v1/auth';

function setup() {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideTestAppConfig(),
      provideTestTransloco({ es: {}, en: {} }),
      provideHttpClient(withInterceptors([erroresApiInterceptor, authInterceptor])),
      provideHttpClientTesting(),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  return {
    store: TestBed.inject(AuthStore),
    httpTesting: TestBed.inject(HttpTestingController),
    sonnerToast,
  };
}

describe('AuthStore', () => {
  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
    localStorage.clear();
    sessionStorage.clear();
  });

  it('tres renovaciones a la vez hacen una sola petición y comparten el resultado', async () => {
    const { store, httpTesting } = setup();

    const renewals = [store.refresh(), store.refresh(), store.refresh()];
    httpTesting.expectOne(`${AUTH_URL}/refresh`).flush(testSession({ accessToken: 'nuevo' }));

    expect(await Promise.all(renewals)).toEqual(['nuevo', 'nuevo', 'nuevo']);
    expect(store.accessToken()).toBe('nuevo');
  });

  it('login guarda la sesión en memoria y no escribe nada en el almacenamiento del navegador', async () => {
    const { store, httpTesting } = setup();

    const login = store.login('ana@empresa.pe', 'ClaveSegura2026');
    const request = httpTesting.expectOne(`${AUTH_URL}/login`);
    request.flush(testSession());
    await login;

    expect(request.request.body).toEqual({
      email: 'ana@empresa.pe',
      contrasena: 'ClaveSegura2026',
    });
    expect(store.isAuthenticated()).toBe(true);
    expect(store.user()?.nombreCompleto).toBe('Ana Pérez');
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
  });

  it('logout limpia la sesión aunque la petición falle', async () => {
    const { store, httpTesting, sonnerToast } = setup();
    const login = store.login('ana@empresa.pe', 'ClaveSegura2026');
    httpTesting.expectOne(`${AUTH_URL}/login`).flush(testSession());
    await login;

    const logout = store.logout();
    httpTesting
      .expectOne(`${AUTH_URL}/logout`)
      .flush(null, { status: 500, statusText: 'Server Error' });
    await logout;

    expect(store.isAuthenticated()).toBe(false);
    expect(sonnerToast.error).not.toHaveBeenCalled();
  });

  it('las peticiones de /auth/* salen con withCredentials para la cookie de refresh', async () => {
    const { store, httpTesting } = setup();

    const login = store.login('ana@empresa.pe', 'ClaveSegura2026');
    const loginRequest = httpTesting.expectOne(`${AUTH_URL}/login`);
    loginRequest.flush(testSession());
    await login;
    const change = store.changeContext('empresa-1', 'sede-1');
    const contextRequest = httpTesting.expectOne(`${AUTH_URL}/contexto`);
    contextRequest.flush(testSession());
    await change;
    const refresh = store.refresh();
    const refreshRequest = httpTesting.expectOne(`${AUTH_URL}/refresh`);
    refreshRequest.flush(testSession());
    await refresh;
    const logout = store.logout();
    const logoutRequest = httpTesting.expectOne(`${AUTH_URL}/logout`);
    logoutRequest.flush(null);
    await logout;

    for (const request of [loginRequest, contextRequest, refreshRequest, logoutRequest]) {
      expect(request.request.withCredentials).toBe(true);
    }
  });

  it('restaurar la sesión sin cookie no muestra avisos y queda sin sesión', async () => {
    const { store, httpTesting, sonnerToast } = setup();

    const restore = store.restoreSession();
    httpTesting
      .expectOne(`${AUTH_URL}/refresh`)
      .flush({ status: 401, code: 'SESION_INVALIDA' }, { status: 401, statusText: 'Unauthorized' });

    expect(await restore).toBeNull();
    expect(store.isAuthenticated()).toBe(false);
    expect(sonnerToast.error).not.toHaveBeenCalled();
    expect(sonnerToast.warning).not.toHaveBeenCalled();
  });
});
