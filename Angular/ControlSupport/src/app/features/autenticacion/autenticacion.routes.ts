import { Routes } from '@angular/router';
import { authGuard, invitadoGuard } from '../../core/auth/auth.guards';

/** Pantallas de sesión, fuera del shell (design D14). */
export const AUTENTICACION_ROUTES: Routes = [
  {
    path: 'login',
    canMatch: [invitadoGuard],
    loadComponent: () => import('./pages/login.page').then((m) => m.LoginPage),
  },
  {
    path: 'recuperar-contrasena',
    canMatch: [invitadoGuard],
    loadComponent: () =>
      import('./pages/recuperar-contrasena.page').then((m) => m.RecuperarContrasenaPage),
  },
  {
    path: 'restablecer-contrasena',
    canMatch: [invitadoGuard],
    loadComponent: () =>
      import('./pages/restablecer-contrasena.page').then((m) => m.RestablecerContrasenaPage),
  },
  {
    path: 'contexto',
    canMatch: [authGuard],
    loadComponent: () => import('./pages/elegir-contexto.page').then((m) => m.ElegirContextoPage),
  },
];
