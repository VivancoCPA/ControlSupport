import { testSession, TEST_CONTEXT } from '../../../core/auth/auth.testing';
import { setupAuthPages, submitForm, typeInto, visibleFieldErrors } from '../autenticacion.testing';

const OTHER_CONTEXT = { ...TEST_CONTEXT, locationId: 'sede-2', locationNombre: 'Almacén' };

async function signIn(harness: Awaited<ReturnType<typeof setupAuthPages>>['harness']) {
  typeInto(harness, 'login-email', 'ana@empresa.pe');
  typeInto(harness, 'login-password', 'ClaveSegura2026');
  await submitForm(harness);
}

describe('LoginPage', () => {
  it('sin correo muestra el error junto al campo y no llama a la API', async () => {
    const { harness, authApi } = await setupAuthPages({ loginSession: testSession() });
    await harness.navigateByUrl('/login');

    typeInto(harness, 'login-password', 'ClaveSegura2026');
    await submitForm(harness);

    expect(visibleFieldErrors(harness)).toEqual(['auth.validation.emailRequired']);
    expect(authApi.login).not.toHaveBeenCalled();
  });

  it('con un solo contexto entra y vuelve a la ruta pedida', async () => {
    const { harness, router, authApi } = await setupAuthPages({ loginSession: testSession() });
    await harness.navigateByUrl('/login?returnUrl=%2Finicio%3Fdesde%3Dlogin');

    await signIn(harness);

    expect(authApi.login).toHaveBeenCalledWith('ana@empresa.pe', 'ClaveSegura2026');
    expect(router.url).toBe('/inicio?desde=login');
  });

  it('con dos contextos lleva a elegir el contexto', async () => {
    const session = testSession({
      contextos: [TEST_CONTEXT, OTHER_CONTEXT],
      requiereSeleccionContexto: true,
    });
    const { harness, router } = await setupAuthPages({ loginSession: session });
    await harness.navigateByUrl('/login');

    await signIn(harness);

    expect(router.url).toBe('/contexto');
  });

  it('una returnUrl externa se ignora y entra al inicio', async () => {
    const { harness, router } = await setupAuthPages({ loginSession: testSession() });
    await harness.navigateByUrl('/login?returnUrl=%2F%2Fmalicioso.test');

    await signIn(harness);

    expect(router.url).toBe('/inicio');
  });

  it('credenciales rechazadas muestran el mensaje genérico', async () => {
    const { harness, router, sonnerToast } = await setupAuthPages();
    await harness.navigateByUrl('/login');

    await signIn(harness);

    expect(sonnerToast.error).toHaveBeenCalledWith(
      'errors.CREDENCIALES_INVALIDAS',
      expect.anything(),
    );
    expect(router.url).toBe('/login');
  });
});

describe('ElegirContextoPage', () => {
  it('elegir una sede cambia el contexto, avisa y va al inicio', async () => {
    const session = testSession({ contextos: [TEST_CONTEXT, OTHER_CONTEXT] });
    const { harness, router, authApi, sonnerToast } = await setupAuthPages({
      loginSession: session,
      signedIn: true,
    });
    await harness.navigateByUrl('/contexto');

    const buttons = [
      ...(harness.fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>(
        'section button',
      ),
    ];
    expect(buttons.map((button) => button.textContent?.trim())).toEqual([
      'Planta Callao',
      'Almacén',
    ]);
    buttons[1].click();
    await harness.fixture.whenStable();
    await new Promise((resolve) => setTimeout(resolve));

    expect(authApi.changeContext).toHaveBeenCalledWith('empresa-1', 'sede-2');
    expect(sonnerToast.success).toHaveBeenCalledWith('auth.context.changed', expect.anything());
    expect(router.url).toBe('/inicio');
  });
});
