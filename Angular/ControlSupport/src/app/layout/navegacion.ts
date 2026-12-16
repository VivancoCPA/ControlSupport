import { lucideHouse, lucideScrollText } from '@ng-icons/lucide';
import { PERMISOS } from '../core/auth/permisos';

/**
 * Entrada del menú lateral. El texto es una clave de i18n; el ícono, un nombre de @ng-icons/lucide.
 * Con permiso, la entrada solo se muestra si el contexto activo lo tiene (design D10).
 */
export interface NavigationEntry {
  route: string;
  labelKey: string;
  icon: string;
  permiso?: string;
}

/** Entradas del menú lateral. Cada feature agrega la suya aquí (y su ícono en NAVIGATION_ICONS). */
export const NAVIGATION_ENTRIES: readonly NavigationEntry[] = [
  { route: '/inicio', labelKey: 'layout.nav.inicio', icon: 'lucideHouse' },
  {
    route: '/auditoria',
    labelKey: 'layout.nav.auditoria',
    icon: 'lucideScrollText',
    permiso: PERMISOS.AUDITORIA_LEER,
  },
];

export const NAVIGATION_ICONS = { lucideHouse, lucideScrollText };
