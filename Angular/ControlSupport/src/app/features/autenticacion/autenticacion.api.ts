import { HttpClient, HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { buildApiUrl } from '../../core/api/api-url';
import { components } from '../../core/api/api-types';
import { SIN_RENOVACION_DE_SESION } from '../../core/auth/auth.api';
import { AppConfigService } from '../../core/config/app-config.service';
import { GESTIONAR_VALIDACION_EN_PANTALLA } from '../../core/errores/contexto-errores';

type PoliticaContrasenaResponse = components['schemas']['PoliticaContrasenaResponse'];

/** Política de contraseña con números (la API puede declarar los enteros también como texto). */
export interface PasswordPolicy {
  minLength: number;
  maxLength: number;
  requiresUppercase: boolean;
  requiresLowercase: boolean;
  requiresDigit: boolean;
}

/** Recuperación de contraseña: endpoints anónimos de /api/v1/auth (design D8, D9). */
@Injectable({ providedIn: 'root' })
export class AutenticacionApi {
  private readonly http = inject(HttpClient);
  private readonly appConfig = inject(AppConfigService);

  getPasswordPolicy(): Observable<PoliticaContrasenaResponse> {
    return this.http.get<PoliticaContrasenaResponse>(this.url('politica-contrasena'), {
      context: anonymousContext(),
    });
  }

  requestReset(email: string): Observable<unknown> {
    return this.http.post(
      this.url('recuperar-contrasena'),
      { email },
      { context: anonymousContext() },
    );
  }

  resetPassword(token: string, nuevaContrasena: string): Observable<unknown> {
    return this.http.post(
      this.url('restablecer-contrasena'),
      { token, nuevaContrasena },
      { context: anonymousContext().set(GESTIONAR_VALIDACION_EN_PANTALLA, true) },
    );
  }

  private url(path: string): string {
    return buildApiUrl(this.appConfig.value, `auth/${path}`);
  }
}

export function toPasswordPolicy(response: PoliticaContrasenaResponse): PasswordPolicy {
  return {
    minLength: Number(response.longitudMinima),
    maxLength: Number(response.longitudMaxima),
    requiresUppercase: response.requiereMayuscula,
    requiresLowercase: response.requiereMinuscula,
    requiresDigit: response.requiereDigito,
  };
}

function anonymousContext(): HttpContext {
  return new HttpContext().set(SIN_RENOVACION_DE_SESION, true);
}
