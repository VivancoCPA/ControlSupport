import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SONNER_TOAST } from '../avisos/toast.service';
import { provideTestAppConfig } from '../config/app-config.testing';
import { erroresApiInterceptor } from '../errores/errores-api.interceptor';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { authInterceptor } from './auth.interceptor';
import { AuthStore } from './auth.store';
import { testSession } from './auth.testing';

const API = 'http://localhost:5043/api/v1';
const UNAUTHORIZED = { status: 401, statusText: 'Unauthorized' };

async function setup() {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideTestAppConfig(),
      provideTestTransloco({ es: { 'auth.sessionExpired': 'Tu sesión venció.' }, en: {} }),
      provideHttpClient(withInterceptors([erroresApiInterceptor, authInterceptor])),
      provideHttpClientTesting(),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  const store = TestBed.inject(AuthStore);
  const httpTesting = TestBed.inject(HttpTestingController);
  const login = store.login('ana@empresa.pe', 'ClaveSegura2026');
  httpTesting.expectOne(`${API}/auth/login`).flush(testSession({ accessToken: 'viejo' }));
  await login;
  return { store, httpTesting, http: TestBed.inject(HttpClient), sonnerToast };
}

/** Deja que corran las promesas pendientes (la renovación usa una promesa). */
const settle = () => new Promise((resolve) => setTimeout(resolve));

describe('authInterceptor', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('agrega el access token solo a las peticiones de la API', async () => {
    const { http, httpTesting } = await setup();

    http.get(`${API}/perfil`).subscribe();
    http.get('https://otro-servidor.test/datos').subscribe();

    const toApi = httpTesting.expectOne(`${API}/perfil`);
    const external = httpTesting.expectOne('https://otro-servidor.test/datos');
    expect(toApi.request.headers.get('Authorization')).toBe('Bearer viejo');
    expect(external.request.headers.has('Authorization')).toBe(false);
    toApi.flush({});
    external.flush({});
  });

  it('tres 401 a la vez: una sola renovación y tres reintentos con el token nuevo, sin avisos', async () => {
    const { http, httpTesting, sonnerToast } = await setup();
    const results = ['a', 'b', 'c'].map((name) => firstValueFrom(http.get(`${API}/${name}`)));

    for (const name of ['a', 'b', 'c']) {
      httpTesting.expectOne(`${API}/${name}`).flush(null, UNAUTHORIZED);
    }
    httpTesting.expectOne(`${API}/auth/refresh`).flush(testSession({ accessToken: 'nuevo' }));
    await settle();
    for (const name of ['a', 'b', 'c']) {
      const retry = httpTesting.expectOne(`${API}/${name}`);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer nuevo');
      retry.flush({ name });
    }

    expect(await Promise.all(results)).toEqual([{ name: 'a' }, { name: 'b' }, { name: 'c' }]);
    expect(sonnerToast.error).not.toHaveBeenCalled();
    expect(sonnerToast.warning).not.toHaveBeenCalled();
  });

  it('si la renovación falla: limpia la sesión, avisa una vez y lleva al login con la ruta actual', async () => {
    const { http, httpTesting, store, sonnerToast } = await setup();
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'url', 'get').mockReturnValue('/inventario?pagina=2');
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const errors: unknown[] = [];
    http.get(`${API}/a`).subscribe({ error: (error: unknown) => errors.push(error) });
    http.get(`${API}/b`).subscribe({ error: (error: unknown) => errors.push(error) });

    httpTesting.expectOne(`${API}/a`).flush(null, UNAUTHORIZED);
    httpTesting.expectOne(`${API}/b`).flush(null, UNAUTHORIZED);
    httpTesting
      .expectOne(`${API}/auth/refresh`)
      .flush({ status: 401, code: 'SESION_INVALIDA' }, UNAUTHORIZED);
    await settle();

    expect(store.isAuthenticated()).toBe(false);
    expect(errors).toHaveLength(2);
    expect(sonnerToast.warning).toHaveBeenCalledTimes(1);
    expect(sonnerToast.warning).toHaveBeenCalledWith('Tu sesión venció.', expect.anything());
    expect(sonnerToast.error).not.toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/login'], {
      queryParams: { returnUrl: '/inventario?pagina=2' },
    });
  });

  it('un 401 del login no intenta renovar la sesión', async () => {
    const { httpTesting, store } = await setup();

    const login = store.login('ana@empresa.pe', 'Incorrecta2026');
    httpTesting
      .expectOne(`${API}/auth/login`)
      .flush({ status: 401, code: 'CREDENCIALES_INVALIDAS' }, UNAUTHORIZED);

    await expect(login).rejects.toBeInstanceOf(HttpErrorResponse);
    httpTesting.expectNone(`${API}/auth/refresh`);
  });

  it('si el reintento vuelve a dar 401 no hay una segunda renovación', async () => {
    const { http, httpTesting } = await setup();
    const result = firstValueFrom(http.get(`${API}/a`));

    httpTesting.expectOne(`${API}/a`).flush(null, UNAUTHORIZED);
    httpTesting.expectOne(`${API}/auth/refresh`).flush(testSession({ accessToken: 'nuevo' }));
    await settle();
    httpTesting.expectOne(`${API}/a`).flush(null, UNAUTHORIZED);

    await expect(result).rejects.toMatchObject({ status: 401 });
    httpTesting.expectNone(`${API}/auth/refresh`);
  });
});
