import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ToastService } from '../avisos/toast.service';
import { AuthApi, Session, SessionContext } from './auth.api';

export const SESSION_EXPIRED_KEY = 'auth.sessionExpired';

/**
 * Estado de la sesión (design D14). El access token vive solo en memoria (un signal): nunca se escribe en
 * localStorage ni en sessionStorage (CLAUDE.md, regla 8). Al recargar, la sesión se recupera con la cookie
 * de refresh.
 */
@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly api = inject(AuthApi);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly currentSession = signal<Session | null>(null);
  private refreshInFlight: Promise<string> | null = null;

  readonly session = this.currentSession.asReadonly();
  readonly isAuthenticated = computed(() => this.currentSession() !== null);
  readonly accessToken = computed(() => this.currentSession()?.accessToken ?? null);
  readonly user = computed(() => this.currentSession()?.usuario ?? null);
  readonly activeContext = computed(() => this.currentSession()?.contexto ?? null);
  readonly contexts = computed<SessionContext[]>(() => this.currentSession()?.contextos ?? []);
  readonly hasManyContexts = computed(() => this.contexts().length > 1);
  /** Permisos del contexto activo: cambian con el contexto (los calcula la API con la matriz de roles). */
  readonly permissions = computed(
    () => new Set<string>(this.currentSession()?.contexto.permisos ?? []),
  );

  hasPermission(permiso: string): boolean {
    return this.permissions().has(permiso);
  }

  async login(email: string, password: string): Promise<Session> {
    const session = await firstValueFrom(this.api.login(email, password));
    this.currentSession.set(session);
    return session;
  }

  /** Al arrancar: si la cookie de refresh sigue vigente, recupera la sesión; si no, queda sin sesión. */
  async restoreSession(): Promise<Session | null> {
    try {
      await this.refresh();
      return this.currentSession();
    } catch {
      return null;
    }
  }

  /**
   * Renueva el access token. Mientras hay una renovación en curso, todos reciben la misma promesa:
   * varias peticiones con 401 a la vez producen un solo POST /auth/refresh.
   */
  refresh(): Promise<string> {
    this.refreshInFlight ??= this.renew().finally(() => (this.refreshInFlight = null));
    return this.refreshInFlight;
  }

  /** Cierra la sesión en la API (si responde) y siempre la limpia en la web. */
  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.api.logout());
    } catch {
      // Sin respuesta de la API la sesión se cierra igual en la web; el refresh token vence solo.
    } finally {
      this.currentSession.set(null);
    }
  }

  async changeContext(empresaId: string, locationId: string): Promise<Session> {
    const session = await firstValueFrom(this.api.changeContext(empresaId, locationId));
    this.currentSession.set(session);
    return session;
  }

  private async renew(): Promise<string> {
    const hadSession = this.isAuthenticated();
    try {
      const session = await firstValueFrom(this.api.refresh());
      this.currentSession.set(session);
      return session.accessToken;
    } catch (error) {
      this.currentSession.set(null);
      if (hadSession) {
        // La sesión venció o fue revocada mientras se usaba: un solo aviso y de vuelta al login.
        this.toastService.warning(SESSION_EXPIRED_KEY);
        void this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      }
      throw error;
    }
  }
}
