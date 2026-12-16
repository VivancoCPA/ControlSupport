import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { routes } from '../../../app.routes';
import { provideTestSession, testSessionWithPermissions } from '../../../core/auth/auth.testing';
import { PERMISOS } from '../../../core/auth/permisos';
import { SONNER_TOAST } from '../../../core/avisos/toast.service';
import { provideTestAppConfig } from '../../../core/config/app-config.testing';
import { erroresApiInterceptor } from '../../../core/errores/errores-api.interceptor';
import { provideTestTransloco } from '../../../core/idioma/transloco.testing';
import { AuditoriaDetalle, AuditoriaItem, PaginaAuditoria } from '../auditoria.api';

const URL_AUDITORIA = 'http://localhost:5043/api/v1/auditoria';

const TRANSLATIONS = {
  es: {
    'auditoria.titulo': 'Auditoría',
    'auditoria.vacio': 'No hay registros con esos filtros.',
    'auditoria.acciones.LOGIN_FALLIDO': 'Inicio de sesión fallido',
    'auditoria.acciones.CONTRASENA_RESTABLECIDA': 'Contraseña restablecida',
    'auditoria.origenes.WEB': 'Web',
    'auditoria.detalle.sensible': 'cambiado',
    'auditoria.detalle.sinUsuario': 'Usuario desconocido',
  },
  en: {
    'auditoria.acciones.LOGIN_FALLIDO': 'Failed sign-in',
  },
};

function item(overrides: Partial<AuditoriaItem> = {}): AuditoriaItem {
  return {
    id: 'registro-1',
    fechaHora: '2026-12-12T03:30:00Z',
    usuarioId: 'usuario-1',
    usuarioNombre: 'Ana Pérez',
    usuarioEmail: 'ana@empresa.pe',
    accion: 'LOGIN_FALLIDO',
    entidadTipo: 'usuario',
    entidadId: 'usuario-1',
    ip: '10.0.0.5',
    origen: 'WEB',
    ...overrides,
  };
}

function page(items: AuditoriaItem[]): PaginaAuditoria {
  return { items, total: items.length, pagina: 1, tamano: 20 };
}

async function setup() {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes),
      provideTestAppConfig(),
      provideTestTransloco(TRANSLATIONS),
      provideHttpClient(withInterceptors([erroresApiInterceptor])),
      provideHttpClientTesting(),
      provideTestSession(testSessionWithPermissions([PERMISOS.AUDITORIA_LEER])),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  const harness = await RouterTestingHarness.create();
  const httpTesting = TestBed.inject(HttpTestingController);
  await harness.navigateByUrl('/auditoria');
  return { harness, httpTesting, sonnerToast };
}

function root(harness: RouterTestingHarness): HTMLElement {
  return harness.fixture.nativeElement as HTMLElement;
}

function find<T extends HTMLElement = HTMLElement>(
  harness: RouterTestingHarness,
  selector: string,
): T {
  const element = root(harness).querySelector<T>(selector);
  if (!element) {
    throw new Error(`No existe ${selector}.`);
  }
  return element;
}

/** Responde el listado pendiente y devuelve la petición para revisar sus parámetros. */
async function answerList(
  harness: RouterTestingHarness,
  httpTesting: HttpTestingController,
  result: PaginaAuditoria,
) {
  const request = httpTesting.expectOne((req) => req.url === URL_AUDITORIA);
  request.flush(result);
  await harness.fixture.whenStable();
  return request.request;
}

async function typeDate(harness: RouterTestingHarness, id: string, text: string) {
  const input = find<HTMLInputElement>(harness, `#${id}`);
  input.value = text;
  input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: text }));
  input.dispatchEvent(new Event('blur'));
  await harness.fixture.whenStable();
}

async function submit(harness: RouterTestingHarness) {
  find(harness, 'form').dispatchEvent(new Event('submit'));
  await harness.fixture.whenStable();
}

function firstRowCells(harness: RouterTestingHarness): string[] {
  return [...root(harness).querySelectorAll('tbody tr:first-child td')].map(
    (cell) => cell.textContent?.trim() ?? '',
  );
}

describe('AuditoriaPage', () => {
  it('el rango 11/12/2026–11/12/2026 envía las 00:00 de Lima de ese día y del siguiente', async () => {
    const { harness, httpTesting } = await setup();
    await answerList(harness, httpTesting, page([]));

    await typeDate(harness, 'auditoria-desde', '11/12/2026');
    await typeDate(harness, 'auditoria-hasta', '11/12/2026');
    await submit(harness);
    const request = await answerList(harness, httpTesting, page([item()]));

    expect(request.params.get('desde')).toBe('2026-12-11T05:00:00.000Z');
    expect(request.params.get('hasta')).toBe('2026-12-12T05:00:00.000Z');
    expect(request.params.get('pagina')).toBe('1');
  });

  it('la tabla muestra la fecha en hora de Lima y la acción traducida, también en inglés', async () => {
    const { harness, httpTesting } = await setup();
    await answerList(harness, httpTesting, page([item()]));

    const cells = firstRowCells(harness);
    expect(cells[0]).toBe('11/12/2026 22:30');
    expect(cells[1]).toBe('Ana Pérez');
    expect(cells[2]).toBe('Inicio de sesión fallido');

    TestBed.inject(TranslocoService).setActiveLang('en');
    await harness.fixture.whenStable();

    expect(firstRowCells(harness)[2]).toBe('Failed sign-in');
    expect(firstRowCells(harness)[0]).toBe('11/12/2026 22:30');
  });

  it('sin usuario conocido muestra el correo del evento', async () => {
    const { harness, httpTesting } = await setup();

    await answerList(
      harness,
      httpTesting,
      page([item({ usuarioId: null, usuarioNombre: null, usuarioEmail: 'nadie@prueba.pe' })]),
    );

    expect(firstRowCells(harness)[1]).toBe('nadie@prueba.pe');
  });

  it('sin resultados muestra el mensaje vacío', async () => {
    const { harness, httpTesting } = await setup();

    await answerList(harness, httpTesting, page([]));

    expect(root(harness).querySelector('[data-testid="sin-resultados"]')?.textContent?.trim()).toBe(
      'No hay registros con esos filtros.',
    );
    expect(root(harness).querySelector('table')).toBeNull();
  });

  it('el detalle muestra antes y después, y un dato sensible como "cambiado"', async () => {
    const { harness, httpTesting } = await setup();
    await answerList(harness, httpTesting, page([item({ accion: 'CONTRASENA_RESTABLECIDA' })]));

    find(harness, 'tbody tr').click();
    const detalle: AuditoriaDetalle = {
      ...item({ accion: 'CONTRASENA_RESTABLECIDA' }),
      empresaId: null,
      datosAntes: { password_hash: '***', nombre: 'Planta 1' },
      datosDespues: { password_hash: '***', nombre: 'Planta Norte' },
    };
    httpTesting.expectOne(`${URL_AUDITORIA}/registro-1`).flush(detalle);
    await harness.fixture.whenStable();

    const rows = [...document.querySelectorAll('[data-testid="cambios"] tbody tr')].map((row) =>
      [...row.querySelectorAll('td')].map((cell) => cell.textContent?.trim()),
    );
    expect(rows).toEqual([
      ['password_hash', 'cambiado', 'cambiado'],
      ['nombre', 'Planta 1', 'Planta Norte'],
    ]);
  });

  it('un error de la API deja los filtros y el resultado anterior', async () => {
    const { harness, httpTesting, sonnerToast } = await setup();
    await answerList(harness, httpTesting, page([item()]));

    await typeDate(harness, 'auditoria-desde', '11/12/2026');
    await submit(harness);
    httpTesting
      .expectOne((req) => req.url === URL_AUDITORIA)
      .flush(
        { code: 'ERROR_INTERNO', title: 'Error' },
        {
          status: 500,
          statusText: 'Server Error',
          headers: { 'Content-Type': 'application/problem+json' },
        },
      );
    await harness.fixture.whenStable();

    expect(find<HTMLInputElement>(harness, '#auditoria-desde').value).toBe('11/12/2026');
    expect(firstRowCells(harness)[1]).toBe('Ana Pérez');
    expect(sonnerToast.error).toHaveBeenCalled();
  });
});
