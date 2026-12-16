import { HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { throwError } from 'rxjs';
import { routes } from '../../app.routes';
import { SONNER_TOAST } from '../../core/avisos/toast.service';
import { AuthApi, Session } from '../../core/auth/auth.api';
import { AuthStore } from '../../core/auth/auth.store';
import { fakeAuthApi } from '../../core/auth/auth.testing';
import { provideTestAppConfig } from '../../core/config/app-config.testing';
import { erroresApiInterceptor } from '../../core/errores/errores-api.interceptor';
import { provideTestTransloco } from '../../core/idioma/transloco.testing';

export const TRANSLATED_ERRORS = {
  'errors.TOKEN_RECUPERACION_INVALIDO': 'El enlace venció.',
};

/**
 * Las pantallas de sesión con las rutas reales. `loginSession` es lo que responde el login; con
 * `signedIn` la prueba arranca con esa sesión ya iniciada. Casi sin traducciones: se ven las claves
 * (salvo los códigos de error, que el interceptor solo usa si están traducidos).
 */
export async function setupAuthPages(options: { loginSession?: Session; signedIn?: boolean } = {}) {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  const authApi = fakeAuthApi(options.loginSession ?? null);
  authApi.refresh.mockReturnValue(
    throwError(() => new HttpErrorResponse({ status: 401, statusText: 'Unauthorized' })),
  );
  TestBed.configureTestingModule({
    providers: [
      provideRouter(routes),
      provideTestAppConfig(),
      provideTestTransloco({ es: TRANSLATED_ERRORS, en: {} }),
      provideHttpClient(withInterceptors([erroresApiInterceptor])),
      provideHttpClientTesting(),
      { provide: SONNER_TOAST, useValue: sonnerToast },
      { provide: AuthApi, useValue: authApi },
    ],
  });
  if (options.signedIn && options.loginSession) {
    await TestBed.inject(AuthStore).login('ana@empresa.pe', 'x');
  }
  return {
    harness: await RouterTestingHarness.create(),
    router: TestBed.inject(Router),
    authApi,
    sonnerToast,
  };
}

/** Escribe en el input con ese id como lo haría el usuario. */
export function typeInto(harness: RouterTestingHarness, id: string, value: string): void {
  const input = (harness.fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(
    `#${id}`,
  );
  if (!input) {
    throw new Error(`No existe el campo #${id}.`);
  }
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

/** Envía el formulario de la pantalla y espera a que termine lo que dispara. */
export async function submitForm(harness: RouterTestingHarness): Promise<void> {
  (harness.fixture.nativeElement as HTMLElement)
    .querySelector<HTMLButtonElement>('button[type="submit"]')
    ?.click();
  await harness.fixture.whenStable();
  await new Promise((resolve) => setTimeout(resolve));
  await harness.fixture.whenStable();
}

/** Textos de los errores visibles junto a los campos. */
export function visibleFieldErrors(harness: RouterTestingHarness): string[] {
  return [
    ...(harness.fixture.nativeElement as HTMLElement).querySelectorAll<HTMLElement>(
      'hlm-field-error:not([hidden])',
    ),
  ].map((element) => element.textContent?.trim() ?? '');
}
