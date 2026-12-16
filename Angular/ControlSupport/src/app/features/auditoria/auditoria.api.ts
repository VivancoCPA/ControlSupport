import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { buildApiUrl } from '../../core/api/api-url';
import { components } from '../../core/api/api-types';
import { AppConfigService } from '../../core/config/app-config.service';

export type AuditoriaItem = components['schemas']['AuditoriaItem'];
export type AuditoriaDetalle = components['schemas']['AuditoriaDetalle'];
export type PaginaAuditoria = components['schemas']['PaginaResponseOfAuditoriaItem'];

/** Acciones que registra la API (AccionesAuditoria); cada una tiene su clave auditoria.acciones.<ACCION>. */
export const ACCIONES_AUDITORIA = [
  'CREAR',
  'ACTUALIZAR',
  'ELIMINAR',
  'LOGIN_EXITOSO',
  'LOGIN_FALLIDO',
  'CUENTA_BLOQUEADA',
  'REUTILIZACION_REFRESH_TOKEN',
  'SESION_CERRADA',
  'SESIONES_REVOCADAS',
  'CONTRASENA_RESTABLECIDA',
  'CONTEXTO_CAMBIADO',
] as const;

/** Filtros del listado tal como los recibe la API (instantes en ISO UTC). */
export interface FiltrosAuditoria {
  desde?: string;
  hasta?: string;
  usuario?: string;
  accion?: string;
  entidadTipo?: string;
}

/** Consulta de la auditoría: GET /api/v1/auditoria y /auditoria/{id} (permiso AUDITORIA_LEER). */
@Injectable({ providedIn: 'root' })
export class AuditoriaApi {
  private readonly http = inject(HttpClient);
  private readonly appConfig = inject(AppConfigService);

  list(filtros: FiltrosAuditoria, pagina: number): Observable<PaginaAuditoria> {
    let params = new HttpParams().set('pagina', pagina);
    for (const [clave, valor] of Object.entries(filtros)) {
      if (valor) {
        params = params.set(clave, valor);
      }
    }
    return this.http.get<PaginaAuditoria>(buildApiUrl(this.appConfig.value, 'auditoria'), {
      params,
    });
  }

  get(id: string): Observable<AuditoriaDetalle> {
    return this.http.get<AuditoriaDetalle>(
      buildApiUrl(this.appConfig.value, `auditoria/${encodeURIComponent(id)}`),
    );
  }
}
