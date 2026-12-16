import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../app.routes';
import { Session } from '../core/auth/auth.api';
import { AuthStore } from '../core/auth/auth.store';
import {
  TEST_CONTEXT,
  provideTestSession,
  testContext,
  testSession,
  testSessionWithPermissions,
} from '../core/auth/auth.testing';
import { PERMISOS } from '../core/auth/permisos';
import { provideTestAppConfig } from '../core/config/app-config.testing';
import { LanguageService } from '../core/idioma/idioma.service';
import { provideTestTransloco } from '../core/idioma/transloco.testing';
import { ThemeService } from '../core/tema/tema.service';

const TRANSLATIONS = {
  es: {
    'common.appName': 'Control de Inventario IT',
    'layout.nav.inicio': 'Inicio',
    'layout.nav.auditoria': 'Auditoría',
    'layout.navigation': 'Navegación principal',
    'layout.openMenu': 'Abrir menú',
    'layout.userMenu': 'Menú de usuario',
    'language.label': 'Idioma',
    'language.es': 'Español',
    'language.en': 'English',
    'theme.label': 'Tema',
    'theme.system': 'Sistema',
    'theme.light': 'Claro',
    'theme.dark': 'Oscuro',
    'inicio.title': 'Bienvenido',
    'inicio.subtitle': 'Sistema de inventario y soporte IT',
    'layout.changeContext': 'Cambiar empresa o sede',
    'layout.logout': 'Cerrar sesión',
    'auth.login.title': 'Iniciar sesión',
  },
  en: {},
};

async function setup(session: Session | null = testSession()) {
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes),
      provideTestAppConfig(),
      provideTestTransloco(TRANSLATIONS),
      provideHttpClient(),
      provideHttpClientTesting(),
      provideTestSession(session),
    ],
  });
  const harness = await RouterTestingHarness.create();
  return { harness, router: TestBed.inject(Router) };
}

/** Abre el menú desplegable del botón con esa etiqueta y elige la opción con ese texto. */
async function chooseFromMenu(
  harness: RouterTestingHarness,
  triggerLabel: string,
  optionText: string,
) {
  const trigger = harness.routeNativeElement
    ?.closest('app-shell')
    ?.querySelector<HTMLButtonElement>(`button[aria-label="${triggerLabel}"]`);
  trigger?.click();
  await harness.fixture.whenStable();
  const option = [...document.querySelectorAll<HTMLButtonElement>('[hlmDropdownMenuRadio]')].find(
    (button) => button.textContent?.trim() === optionText,
  );
  option?.click();
  await harness.fixture.whenStable();
  return { trigger, option };
}

async function openUserMenu(harness: RouterTestingHarness) {
  (harness.fixture.nativeElement as HTMLElement)
    .querySelector<HTMLButtonElement>('button[aria-label="Menú de usuario"]')
    ?.click();
  await harness.fixture.whenStable();
}

describe('Shell y rutas', () => {
  it('la ruta raíz termina en /inicio y muestra la página de bienvenida', async () => {
    const { harness, router } = await setup();

    await harness.navigateByUrl('/');

    expect(router.url).toBe('/inicio');
    expect(harness.routeNativeElement?.textContent).toContain('Bienvenido');
  });

  it('una ruta desconocida termina en /inicio', async () => {
    const { harness, router } = await setup();

    await harness.navigateByUrl('/no-existe/tampoco');

    expect(router.url).toBe('/inicio');
  });

  it('muestra la barra superior y marca activa la entrada Inicio del menú lateral', async () => {
    const { harness } = await setup();

    await harness.navigateByUrl('/inicio');
    const shell = harness.fixture.nativeElement as HTMLElement;
    const activeLink = shell.querySelector('aside a[aria-current="page"]');

    expect(shell.querySelector('header')?.textContent).toContain('Control de Inventario IT');
    expect(activeLink?.textContent?.trim()).toBe('Inicio');
  });

  it('sin sesión, una ruta protegida lleva al login con la ruta pedida', async () => {
    const { harness, router } = await setup(null);

    await harness.navigateByUrl('/inicio');

    expect(router.url).toBe('/login?returnUrl=%2Finicio');
  });

  it('con sesión, la barra muestra empresa · sede y sin más contextos no ofrece cambiarlo', async () => {
    const { harness } = await setup();
    await harness.navigateByUrl('/inicio');
    const shell = harness.fixture.nativeElement as HTMLElement;

    expect(shell.querySelector('[data-testid="active-context"]')?.textContent).toBe(
      'Minera Norte · Planta Callao',
    );
    await openUserMenu(harness);
    expect(document.querySelector('[data-testid="change-context"]')).toBeNull();
    expect(document.querySelector('[data-testid="logout"]')).not.toBeNull();
  });

  it('con dos contextos el menú de usuario ofrece cambiar empresa o sede', async () => {
    const otherContext = { ...TEST_CONTEXT, locationId: 'sede-2', locationNombre: 'Almacén' };
    const { harness } = await setup(testSession({ contextos: [TEST_CONTEXT, otherContext] }));
    await harness.navigateByUrl('/inicio');

    await openUserMenu(harness);

    expect(document.querySelector('[data-testid="change-context"]')).not.toBeNull();
  });

  it('cerrar sesión llama a logout y vuelve al login', async () => {
    const { harness, router } = await setup();
    await harness.navigateByUrl('/inicio');
    const logout = vi.spyOn(TestBed.inject(AuthStore), 'logout');

    await openUserMenu(harness);
    document.querySelector<HTMLButtonElement>('[data-testid="logout"]')?.click();
    await harness.fixture.whenStable();

    expect(logout).toHaveBeenCalled();
    expect(router.url).toBe('/login');
  });

  it('elegir Oscuro en el menú de usuario fija la preferencia de tema', async () => {
    const { harness } = await setup();
    await harness.navigateByUrl('/inicio');
    const setPreference = vi.spyOn(TestBed.inject(ThemeService), 'setPreference');

    const { option } = await chooseFromMenu(harness, 'Menú de usuario', 'Oscuro');

    expect(option).toBeDefined();
    expect(setPreference).toHaveBeenCalledWith('dark');
    // Con sesión, la preferencia también se guarda en el perfil.
    TestBed.inject(HttpTestingController)
      .expectOne('http://localhost:5043/api/v1/perfil/preferencias')
      .flush(null);
  });

  it('elegir English en el selector de idioma cambia el idioma', async () => {
    const { harness } = await setup();
    await harness.navigateByUrl('/inicio');
    const setLanguage = vi
      .spyOn(TestBed.inject(LanguageService), 'setLanguage')
      .mockResolvedValue(undefined);

    const { option } = await chooseFromMenu(harness, 'Idioma', 'English');

    expect(option).toBeDefined();
    expect(setLanguage).toHaveBeenCalledWith('en');
  });
});

describe('Menú lateral por permiso', () => {
  function menuLabels(harness: RouterTestingHarness): string[] {
    const shell = harness.fixture.nativeElement as HTMLElement;
    return [...shell.querySelectorAll('aside a')].map((link) => link.textContent?.trim() ?? '');
  }

  it('con AUDITORIA_LEER (Admin) muestra Inicio y Auditoría', async () => {
    const { harness } = await setup(testSessionWithPermissions([PERMISOS.AUDITORIA_LEER]));

    await harness.navigateByUrl('/inicio');

    expect(menuLabels(harness)).toEqual(['Inicio', 'Auditoría']);
  });

  it('sin el permiso (Solicitante) solo muestra Inicio', async () => {
    const { harness } = await setup(
      testSessionWithPermissions(['CATALOGO_LEER', 'SOLICITUDES_CREAR']),
    );

    await harness.navigateByUrl('/inicio');

    expect(menuLabels(harness)).toEqual(['Inicio']);
  });

  it('al cambiar a un contexto sin el permiso la entrada desaparece sin recargar', async () => {
    const admin = testContext({ permisos: [PERMISOS.AUDITORIA_LEER] });
    const solicitante = testContext({
      empresaId: 'empresa-2',
      locationId: 'sede-2',
      permisos: ['CATALOGO_LEER'],
    });
    const { harness } = await setup(
      testSession({ contexto: admin, contextos: [admin, solicitante] }),
    );
    await harness.navigateByUrl('/inicio');
    expect(menuLabels(harness)).toContain('Auditoría');

    await TestBed.inject(AuthStore).changeContext('empresa-2', 'sede-2');
    await harness.fixture.whenStable();

    expect(menuLabels(harness)).toEqual(['Inicio']);
  });
});
