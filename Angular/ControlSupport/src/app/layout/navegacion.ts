import { lucideHouse } from '@ng-icons/lucide';

/** Entrada del menú lateral. El texto es una clave de i18n; el ícono, un nombre de @ng-icons/lucide. */
export interface NavigationEntry {
  route: string;
  labelKey: string;
  icon: string;
}

/**
 * Entradas del menú lateral. Cada feature agrega la suya aquí (y su ícono en NAVIGATION_ICONS).
 * TODO(F0-4): filtrar las entradas según el rol del usuario.
 */
export const NAVIGATION_ENTRIES: readonly NavigationEntry[] = [
  { route: '/inicio', labelKey: 'layout.nav.inicio', icon: 'lucideHouse' },
];

export const NAVIGATION_ICONS = { lucideHouse };
