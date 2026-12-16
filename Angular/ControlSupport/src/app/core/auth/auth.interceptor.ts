import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { isApiUrl } from '../api/api-url';
import { AppConfigService } from '../config/app-config.service';
import { SIN_RENOVACION_DE_SESION } from './auth.api';
import { AuthStore } from './auth.store';

/**
 * Agrega el access token a las peticiones a la API y, ante un 401, renueva la sesión una sola vez
 * (compartida por todas las peticiones) y reintenta la petición una vez (design D14). Si la renovación
 * falla, AuthStore avisa y lleva al login. Las peticiones de /auth/* no se renuevan.
 */
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const authStore = inject(AuthStore);
  if (!isApiUrl(inject(AppConfigService).value, request.url)) {
    return next(request);
  }

  return next(withToken(request, authStore.accessToken())).pipe(
    catchError((error: unknown) => {
      const canRenew =
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        !request.context.get(SIN_RENOVACION_DE_SESION);
      if (!canRenew) {
        return throwError(() => error);
      }
      // El reintento no vuelve a pasar por este catchError: un segundo 401 llega tal cual.
      return from(authStore.refresh()).pipe(
        catchError(() => throwError(() => error)),
        switchMap((accessToken) => next(withToken(request, accessToken))),
      );
    }),
  );
};

function withToken<T>(request: HttpRequest<T>, accessToken: string | null): HttpRequest<T> {
  return accessToken
    ? request.clone({ setHeaders: { Authorization: `Bearer ${accessToken}` } })
    : request;
}
