import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { catchError, throwError } from 'rxjs';
import { ToastService, ToastMessageOptions } from '../avisos/toast.service';
import { GESTIONAR_VALIDACION_EN_PANTALLA, SIN_AVISO_DE_ERROR } from './contexto-errores';
import { ApiProblem, VALIDATION_FAILED_CODE, readApiProblem } from './problem-details';

export const UNKNOWN_ERROR_KEY = 'errors.DESCONOCIDO';
export const NO_CONNECTION_KEY = 'errors.SIN_CONEXION';
const TRACE_ID_KEY = 'errors.traceId';

/**
 * Convierte los errores de la API en un aviso traducido a partir del code del ProblemDetails
 * (GUIA_FRONTEND §6) y vuelve a lanzar el error para que la pantalla también pueda reaccionar.
 * Es el interceptor externo: ve el resultado final después de la renovación de authInterceptor. Ignora los
 * 401: una sesión renovada no debe avisar nada, y una vencida la avisa AuthStore (design D14).
 */
export const erroresApiInterceptor: HttpInterceptorFn = (request, next) => {
  const toastService = inject(ToastService);
  const transloco = inject(TranslocoService);

  return next(request).pipe(
    catchError((error: unknown) => {
      const showToast =
        error instanceof HttpErrorResponse &&
        error.status !== 401 &&
        !request.context.get(SIN_AVISO_DE_ERROR);
      if (showToast) {
        const problem = readApiProblem(error);
        const screenHandlesValidation =
          request.context.get(GESTIONAR_VALIDACION_EN_PANTALLA) &&
          problem?.code === VALIDATION_FAILED_CODE;
        if (!screenHandlesValidation) {
          const messageKey = getErrorMessageKey(error, problem, transloco);
          toastService.error(messageKey, getTraceIdDescription(problem));
        }
      }
      return throwError(() => error);
    }),
  );
};

function getErrorMessageKey(
  error: HttpErrorResponse,
  problem: ApiProblem | null,
  transloco: TranslocoService,
): string {
  if (error.status === 0) {
    return NO_CONNECTION_KEY;
  }
  if (problem?.code) {
    const codeKey = `errors.${problem.code}`;
    const translations = transloco.getTranslation(transloco.getActiveLang());
    if (codeKey in translations) {
      return codeKey;
    }
  }
  return UNKNOWN_ERROR_KEY;
}

/** En errores del servidor (5xx) se muestra el traceId para que el usuario pueda reportarlo. */
function getTraceIdDescription(problem: ApiProblem | null): ToastMessageOptions {
  if (problem?.traceId && problem.status >= 500) {
    return { description: { key: TRACE_ID_KEY, params: { traceId: problem.traceId } } };
  }
  return {};
}
