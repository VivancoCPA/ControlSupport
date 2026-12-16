/**
 * Lectura y escritura de preferencias de interfaz en localStorage (tema e idioma).
 * Nunca se guardan tokens ni datos sensibles aquí (CLAUDE.md, regla 8).
 * Si el navegador bloquea localStorage, la preferencia simplemente no persiste.
 */
export function readLocalPreference(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

export function saveLocalPreference(key: string, value: string): void {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Almacenamiento no disponible: la preferencia vale solo para esta sesión.
  }
}
