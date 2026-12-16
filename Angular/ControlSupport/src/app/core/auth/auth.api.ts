import { HttpClient, HttpContext, HttpContextToken } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { buildApiUrl } from '../api/api-url';
import { components } from '../api/api-types';
import { AppConfigService } from '../config/app-config.service';
import { GESTIONAR_VALIDACION_EN_PANTALLA, SIN_AVISO_DE_ERROR } from '../errores/contexto-errores';

export type Session = components['schemas']['SesionResponse'];
export type SessionContext = components['schemas']['ContextoSesion'];
export type SessionPreferences = components['schemas']['PreferenciasSesion'];

/** Las peticiones de /auth/* no se renuevan ni se reintentan ante un 401 (design D14). */
export const SIN_RENOVACION_DE_SESION = new HttpContextToken<boolean>(() => false);

/**
 * Endpoints de sesión de /api/v1/auth. Todas las peticiones van con withCredentials: la cookie de refresh
 * (HttpOnly) la maneja el navegador y nunca llega al código.
 */
@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);
  private readonly appConfig = inject(AppConfigService);

  login(email: string, contrasena: string): Observable<Session> {
    return this.http.post<Session>(
      this.url('login'),
      { email, contrasena },
      { withCredentials: true, context: authContext().set(GESTIONAR_VALIDACION_EN_PANTALLA, true) },
    );
  }

  /** Sin avisos: un refresh fallido lo resuelve AuthStore (sesión vencida o sin sesión al arrancar). */
  refresh(): Observable<Session> {
    return this.http.post<Session>(this.url('refresh'), null, {
      withCredentials: true,
      context: authContext().set(SIN_AVISO_DE_ERROR, true),
    });
  }

  logout(): Observable<unknown> {
    return this.http.post(this.url('logout'), null, {
      withCredentials: true,
      context: authContext().set(SIN_AVISO_DE_ERROR, true),
    });
  }

  changeContext(empresaId: string, locationId: string): Observable<Session> {
    return this.http.post<Session>(
      this.url('contexto'),
      { empresaId, locationId },
      { withCredentials: true, context: authContext() },
    );
  }

  private url(path: string): string {
    return buildApiUrl(this.appConfig.value, `auth/${path}`);
  }
}

function authContext(): HttpContext {
  return new HttpContext().set(SIN_RENOVACION_DE_SESION, true);
}
