/**
 * Permisos que usa la web para mostrar menús y proteger rutas (design D10). Son los códigos de la API;
 * la matriz de qué rol tiene cada permiso vive solo en la API y llega en la sesión (contexto.permisos).
 */
export const PERMISOS = {
  AUDITORIA_LEER: 'AUDITORIA_LEER',
} as const;

export type Permiso = (typeof PERMISOS)[keyof typeof PERMISOS];
