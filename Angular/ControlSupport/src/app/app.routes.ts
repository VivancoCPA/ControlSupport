import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guards';
import { AUTENTICACION_ROUTES } from './features/autenticacion/autenticacion.routes';
import { ShellComponent } from './layout/shell.component';

export const routes: Routes = [
  // Login, recuperación y elección de contexto: fuera del shell.
  ...AUTENTICACION_ROUTES,
  {
    path: '',
    component: ShellComponent,
    canMatch: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'inicio' },
      {
        path: 'inicio',
        loadChildren: () => import('./features/inicio/inicio.routes').then((m) => m.INICIO_ROUTES),
      },
    ],
  },
  // Cualquier ruta desconocida vuelve al inicio (o al login, si no hay sesión).
  { path: '**', redirectTo: '' },
];
