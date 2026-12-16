import {
  HttpClient,
  HttpContext,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { SONNER_TOAST } from '../avisos/toast.service';
import { provideTestAppConfig } from '../config/app-config.testing';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { GESTIONAR_VALIDACION_EN_PANTALLA, SIN_AVISO_DE_ERROR } from './contexto-errores';
import { erroresApiInterceptor } from './errores-api.interceptor';
import { getFieldErrors } from './problem-details';

const URL = '/api/v1/prueba';

function setup() {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideTestAppConfig(),
      provideTestTransloco({
        es: {
          'errors.RECURSO_NO_ENCONTRADO': 'No se encontró el recurso.',
          'errors.LIMITE_PETICIONES_EXCEDIDO': 'Demasiadas peticiones.',
          'errors.VALIDACION_FALLIDA': 'Hay campos inválidos.',
          'errors.ERROR_INTERNO': 'Error del servidor.',
          'errors.DESCONOCIDO': 'Error inesperado.',
          'errors.SIN_CONEXION': 'Sin conexión.',
          'errors.traceId': 'Código de rastreo: {{traceId}}',
        },
        en: {
          'errors.RECURSO_NO_ENCONTRADO': 'Resource not found.',
          'errors.DESCONOCIDO': 'Unexpected error.',
        },
      }),
      provideHttpClient(withInterceptors([erroresApiInterceptor])),
      provideHttpClientTesting(),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  return {
    http: TestBed.inject(HttpClient),
    httpTesting: TestBed.inject(HttpTestingController),
    transloco: TestBed.inject(TranslocoService),
    sonnerToast,
  };
}

/** Hace la petición, responde con el error indicado y devuelve el error que recibe el suscriptor. */
function requestWithError(
  setupResult: ReturnType<typeof setup>,
  respond: (request: ReturnType<HttpTestingController['expectOne']>) => void,
  context = new HttpContext(),
): HttpErrorResponse | undefined {
  let receivedError: HttpErrorResponse | undefined;
  setupResult.http.get(URL, { context }).subscribe({
    error: (error: HttpErrorResponse) => (receivedError = error),
  });
  respond(setupResult.httpTesting.expectOne(URL));
  return receivedError;
}

function problem(status: number, body: object) {
  return (request: ReturnType<HttpTestingController['expectOne']>) =>
    request.flush(body, { status, statusText: 'Error' });
}

describe('erroresApiInterceptor', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('traduce un code conocido y vuelve a lanzar el error', () => {
    const context = setup();

    const error = requestWithError(
      context,
      problem(429, { status: 429, code: 'LIMITE_PETICIONES_EXCEDIDO' }),
    );

    expect(context.sonnerToast.error).toHaveBeenCalledWith(
      'Demasiadas peticiones.',
      expect.objectContaining({ duration: Number.POSITIVE_INFINITY }),
    );
    expect(error?.status).toBe(429);
  });

  it.each([
    ['un code sin traducción', { code: 'CODIGO_NUEVO' }],
    ['un cuerpo sin code', { title: 'Bad Request' }],
  ])('muestra el mensaje genérico con %s', (_caso, body) => {
    const context = setup();

    requestWithError(context, problem(409, body));

    expect(context.sonnerToast.error).toHaveBeenCalledWith('Error inesperado.', expect.anything());
  });

  it('muestra el mensaje genérico si la respuesta no es JSON', () => {
    const context = setup();

    requestWithError(context, (request) =>
      request.flush('<html>Bad gateway</html>', { status: 502, statusText: 'Bad Gateway' }),
    );

    expect(context.sonnerToast.error).toHaveBeenCalledWith('Error inesperado.', expect.anything());
  });

  it('muestra el aviso de falta de conexión si no hubo respuesta del servidor', () => {
    const context = setup();

    const error = requestWithError(context, (request) =>
      request.error(new ProgressEvent('error'), { status: 0 }),
    );

    expect(context.sonnerToast.error).toHaveBeenCalledWith('Sin conexión.', expect.anything());
    expect(error?.status).toBe(0);
  });

  it('agrega el traceId como descripción en los errores del servidor', () => {
    const context = setup();

    requestWithError(context, problem(500, { code: 'ERROR_INTERNO', traceId: '00-abc-01' }));

    expect(context.sonnerToast.error).toHaveBeenCalledWith('Error del servidor.', {
      duration: Number.POSITIVE_INFINITY,
      description: 'Código de rastreo: 00-abc-01',
    });
  });

  it('no muestra aviso de VALIDACION_FALLIDA si la pantalla gestiona la validación', () => {
    const context = setup();
    const body = {
      code: 'VALIDACION_FALLIDA',
      errors: { nombre: ['Es obligatorio.'], cantidad: ['Debe ser mayor que cero.'] },
    };

    const error = requestWithError(
      context,
      problem(400, body),
      new HttpContext().set(GESTIONAR_VALIDACION_EN_PANTALLA, true),
    );

    expect(context.sonnerToast.error).not.toHaveBeenCalled();
    expect(error && getFieldErrors(error)).toEqual(body.errors);
  });

  it('muestra el aviso de VALIDACION_FALLIDA si la petición no gestiona la validación', () => {
    const context = setup();

    requestWithError(context, problem(400, { code: 'VALIDACION_FALLIDA', errors: {} }));

    expect(context.sonnerToast.error).toHaveBeenCalledWith(
      'Hay campos inválidos.',
      expect.anything(),
    );
  });

  it('con la gestión en pantalla, otros códigos siguen mostrando el aviso', () => {
    const context = setup();

    requestWithError(
      context,
      problem(404, { code: 'RECURSO_NO_ENCONTRADO' }),
      new HttpContext().set(GESTIONAR_VALIDACION_EN_PANTALLA, true),
    );

    expect(context.sonnerToast.error).toHaveBeenCalledWith(
      'No se encontró el recurso.',
      expect.anything(),
    );
  });

  it('no muestra ningún aviso si la petición lo desactiva', () => {
    const context = setup();

    const error = requestWithError(
      context,
      problem(500, { code: 'ERROR_INTERNO' }),
      new HttpContext().set(SIN_AVISO_DE_ERROR, true),
    );

    expect(context.sonnerToast.error).not.toHaveBeenCalled();
    expect(error?.status).toBe(500);
  });

  it('con el idioma activo en inglés el aviso sale en inglés', () => {
    const context = setup();
    context.transloco.setActiveLang('en');

    requestWithError(context, problem(404, { code: 'RECURSO_NO_ENCONTRADO' }));

    expect(context.sonnerToast.error).toHaveBeenCalledWith(
      'Resource not found.',
      expect.anything(),
    );
  });
});
