import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { AuthStore } from './auth.store';

export const HOME_URL = '/inicio';

/** Solo con sesión. Sin sesión, al login con la ruta pedida en ?returnUrl= para volver después. */
export const authGuard: CanMatchFn = () => {
  if (inject(AuthStore).isAuthenticated()) {
    return true;
  }
  const router = inject(Router);
  const attemptedUrl = router.currentNavigation()?.extractedUrl;
  const returnUrl = attemptedUrl ? router.serializeUrl(attemptedUrl) : '/';
  return router.createUrlTree(['/login'], {
    queryParams: returnUrl === '/' ? {} : { returnUrl },
  });
};

/** Solo sin sesión (login y recuperación). Con sesión, al inicio. */
export const invitadoGuard: CanMatchFn = () =>
  inject(AuthStore).isAuthenticated() ? inject(Router).createUrlTree([HOME_URL]) : true;

/**
 * La URL de retorno solo puede ser una ruta interna: empieza con "/" y no con "//" ni "/\", que el
 * navegador interpreta como otro servidor (evita redirecciones abiertas).
 */
export function safeReturnUrl(value: string | null | undefined): string {
  return value && /^\/(?![/\\])/.test(value) ? value : HOME_URL;
}
