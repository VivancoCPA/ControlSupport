import { HttpErrorResponse } from '@angular/common/http';

/** Lo que la web usa de un ProblemDetails de la API (RFC 9457 + code y traceId; plataforma-api). */
export interface ApiProblem {
  status: number;
  /** Código estable en MAYÚSCULAS_CON_GUION_BAJO, por ejemplo STOCK_INSUFICIENTE. */
  code: string | null;
  traceId: string | null;
  /** Mensajes por nombre de campo (solo en VALIDACION_FALLIDA). */
  errors: Record<string, string[]>;
}

export const VALIDATION_FAILED_CODE = 'VALIDACION_FALLIDA';

/**
 * Lee el ProblemDetails de una respuesta de error. Devuelve null si no hubo respuesta del servidor
 * (status 0) o si el cuerpo no es un objeto JSON; los campos ausentes o con otro tipo quedan en null.
 */
export function readApiProblem(error: HttpErrorResponse): ApiProblem | null {
  if (error.status === 0 || !isRecord(error.error)) {
    return null;
  }
  const body = error.error;
  return {
    status: error.status,
    code: readText(body['code']),
    traceId: readText(body['traceId']),
    errors: readFieldErrors(body['errors']),
  };
}

/** Mensajes de validación por campo, para mostrarlos junto a cada campo del formulario. */
export function getFieldErrors(error: HttpErrorResponse): Record<string, string[]> {
  return readApiProblem(error)?.errors ?? {};
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function readText(value: unknown): string | null {
  return typeof value === 'string' && value.trim() !== '' ? value : null;
}

function readFieldErrors(value: unknown): Record<string, string[]> {
  if (!isRecord(value)) {
    return {};
  }
  const fieldErrors: Record<string, string[]> = {};
  for (const [field, messages] of Object.entries(value)) {
    if (Array.isArray(messages)) {
      fieldErrors[field] = messages.filter(
        (message): message is string => typeof message === 'string',
      );
    }
  }
  return fieldErrors;
}
