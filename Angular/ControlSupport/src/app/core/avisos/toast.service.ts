import { Injectable, InjectionToken, inject } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { toast } from '@spartan-ng/brain/sonner';
import { AppConfigService } from '../config/app-config.service';

/** Función de toasts de spartan (sonner). Es un token para poder reemplazarla en las pruebas. */
export const SONNER_TOAST = new InjectionToken<typeof toast>('SONNER_TOAST', {
  providedIn: 'root',
  factory: () => toast,
});

/** Parámetros de interpolación de una clave de i18n, por ejemplo { traceId: '...' }. */
export type TranslationParams = Record<string, unknown>;

export interface ToastMessageOptions {
  /** Parámetros de la clave de i18n del mensaje. */
  params?: TranslationParams;
  /** Texto secundario bajo el mensaje, también por clave de i18n. */
  description?: { key: string; params?: TranslationParams };
}

/**
 * Avisos de resultado de una acción (GUIA_FRONTEND §6). Reciben claves de i18n y se traducen al
 * idioma activo en el momento de mostrarse. Éxito, advertencia e información se cierran solos después
 * de toastDurationMs; los errores quedan hasta que el usuario los cierra.
 */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly sonnerToast = inject(SONNER_TOAST);
  private readonly transloco = inject(TranslocoService);
  private readonly appConfig = inject(AppConfigService);

  success(messageKey: string, options: ToastMessageOptions = {}): void {
    this.sonnerToast.success(this.translate(messageKey, options.params), this.build(options));
  }

  info(messageKey: string, options: ToastMessageOptions = {}): void {
    this.sonnerToast.info(this.translate(messageKey, options.params), this.build(options));
  }

  warning(messageKey: string, options: ToastMessageOptions = {}): void {
    this.sonnerToast.warning(this.translate(messageKey, options.params), this.build(options));
  }

  error(messageKey: string, options: ToastMessageOptions = {}): void {
    this.sonnerToast.error(this.translate(messageKey, options.params), {
      ...this.build(options),
      duration: Number.POSITIVE_INFINITY,
    });
  }

  private build(options: ToastMessageOptions): { duration: number; description?: string } {
    const description = options.description
      ? this.translate(options.description.key, options.description.params)
      : undefined;
    return { duration: this.appConfig.value.toastDurationMs, description };
  }

  private translate(key: string, params?: TranslationParams): string {
    return this.transloco.translate(key, params);
  }
}
