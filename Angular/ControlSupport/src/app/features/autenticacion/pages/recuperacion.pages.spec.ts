import { Location } from '@angular/common';
import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { setupAuthPages, submitForm, typeInto, visibleFieldErrors } from '../autenticacion.testing';

const AUTH_URL = 'http://localhost:5043/api/v1/auth';
const POLICY = {
  longitudMinima: 10,
  longitudMaxima: 128,
  requiereMayuscula: true,
  requiereMinuscula: true,
  requiereDigito: true,
};

describe('RecuperarContrasenaPage', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('enviar el correo muestra siempre el mismo mensaje', async () => {
    const { harness, sonnerToast } = await setupAuthPages();
    await harness.navigateByUrl('/recuperar-contrasena');

    typeInto(harness, 'forgot-email', 'nadie@empresa.pe');
    const submitted = submitForm(harness);
    const request = TestBed.inject(HttpTestingController).expectOne(
      `${AUTH_URL}/recuperar-contrasena`,
    );
    request.flush(null, { status: 202, statusText: 'Accepted' });
    await submitted;
    await harness.fixture.whenStable();

    expect(request.request.body).toEqual({ email: 'nadie@empresa.pe' });
    expect(sonnerToast.success).toHaveBeenCalledWith('auth.forgot.sent', expect.anything());
    expect(harness.routeNativeElement?.textContent).toContain('auth.forgot.sent');
  });

  it('un correo sin formato se marca junto al campo y no se envía', async () => {
    const { harness } = await setupAuthPages();
    await harness.navigateByUrl('/recuperar-contrasena');

    typeInto(harness, 'forgot-email', 'no-es-correo');
    await submitForm(harness);

    expect(visibleFieldErrors(harness)).toEqual(['auth.validation.emailInvalid']);
    TestBed.inject(HttpTestingController).expectNone(`${AUTH_URL}/recuperar-contrasena`);
  });
});

describe('RestablecerContrasenaPage', () => {
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  async function openWithToken() {
    const setup = await setupAuthPages();
    const replaceState = vi.spyOn(TestBed.inject(Location), 'replaceState');
    await setup.harness.navigateByUrl('/restablecer-contrasena?token=abc123');
    TestBed.inject(HttpTestingController)
      .expectOne(`${AUTH_URL}/politica-contrasena`)
      .flush(POLICY);
    await setup.harness.fixture.whenStable();
    return { ...setup, replaceState, httpTesting: TestBed.inject(HttpTestingController) };
  }

  it('quita el token de la barra de direcciones', async () => {
    const { replaceState } = await openWithToken();

    expect(replaceState).toHaveBeenCalledWith('/restablecer-contrasena');
  });

  it('valida la política y la confirmación junto al campo sin llamar a la API', async () => {
    const { harness, httpTesting } = await openWithToken();

    typeInto(harness, 'reset-password', 'corta1');
    typeInto(harness, 'reset-confirm', 'otra');
    await submitForm(harness);

    expect(visibleFieldErrors(harness)).toEqual([
      'auth.validation.minLength',
      'auth.validation.uppercase',
      'auth.validation.mismatch',
    ]);
    httpTesting.expectNone(`${AUTH_URL}/restablecer-contrasena`);
  });

  it('un enlace vencido avisa y ofrece pedir otro', async () => {
    const { harness, httpTesting, sonnerToast } = await openWithToken();

    typeInto(harness, 'reset-password', 'NuevaClave2027');
    typeInto(harness, 'reset-confirm', 'NuevaClave2027');
    const submitted = submitForm(harness);
    httpTesting
      .expectOne(`${AUTH_URL}/restablecer-contrasena`)
      .flush(
        { status: 400, code: 'TOKEN_RECUPERACION_INVALIDO' },
        { status: 400, statusText: 'Bad Request' },
      );
    await submitted;
    await harness.fixture.whenStable();

    expect(sonnerToast.error).toHaveBeenCalledWith('El enlace venció.', expect.anything());
    const link = (harness.fixture.nativeElement as HTMLElement).querySelector(
      'a[href="/recuperar-contrasena"]',
    );
    expect(link?.textContent?.trim()).toBe('auth.reset.requestNew');
  });

  it('con éxito avisa y vuelve al login', async () => {
    const { harness, httpTesting, router, sonnerToast } = await openWithToken();

    typeInto(harness, 'reset-password', 'NuevaClave2027');
    typeInto(harness, 'reset-confirm', 'NuevaClave2027');
    const submitted = submitForm(harness);
    const request = httpTesting.expectOne(`${AUTH_URL}/restablecer-contrasena`);
    request.flush(null, { status: 204, statusText: 'No Content' });
    await submitted;
    await harness.fixture.whenStable();

    expect(request.request.body).toEqual({ token: 'abc123', nuevaContrasena: 'NuevaClave2027' });
    expect(sonnerToast.success).toHaveBeenCalledWith('auth.reset.success', expect.anything());
    expect(router.url).toBe('/login');
  });
});
