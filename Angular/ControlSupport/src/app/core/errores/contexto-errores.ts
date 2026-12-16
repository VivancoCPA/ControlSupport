import { HttpContextToken } from '@angular/common/http';

/**
 * La pantalla muestra junto a cada campo los errores de VALIDACION_FALLIDA de esta petición,
 * así que el interceptor no muestra el aviso global para ese código (design §5).
 */
export const GESTIONAR_VALIDACION_EN_PANTALLA = new HttpContextToken<boolean>(() => false);

/** La petición no muestra ningún aviso de error (por ejemplo, la carga de las traducciones). */
export const SIN_AVISO_DE_ERROR = new HttpContextToken<boolean>(() => false);
