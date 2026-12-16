import { inject } from '@angular/core';
import { CanMatchFn, Router } from '@angular/router';
import { ToastService } from '../avisos/toast.service';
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

export const ACCESS_DENIED_KEY = 'acceso.denegado';

/**
 * Solo si el contexto activo tiene el permiso (design D10). Si no, avisa y lleva al inicio. Se reevalúa
 * en cada navegación, así que tras cambiar a un contexto sin el permiso la ruta deja de abrirse.
 */
export function permisoGuard(permiso: string): CanMatchFn {
  return () => {
    if (inject(AuthStore).hasPermission(permiso)) {
      return true;
    }
    inject(ToastService).warning(ACCESS_DENIED_KEY);
    return inject(Router).createUrlTree([HOME_URL]);
  };
}

/**
 * La URL de retorno solo puede ser una ruta interna: empieza con "/" y no con "//" ni "/\", que el
 * navegador interpreta como otro servidor (evita redirecciones abiertas).
 */
export function safeReturnUrl(value: string | null | undefined): string {
  return value && /^\/(?![/\\])/.test(value) ? value : HOME_URL;
}
