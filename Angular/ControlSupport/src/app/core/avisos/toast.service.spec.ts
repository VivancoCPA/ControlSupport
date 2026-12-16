import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import { provideTestAppConfig } from '../config/app-config.testing';
import { provideTestTransloco } from '../idioma/transloco.testing';
import { SONNER_TOAST, ToastService } from './toast.service';

function setup() {
  const sonnerToast = { success: vi.fn(), info: vi.fn(), warning: vi.fn(), error: vi.fn() };
  TestBed.configureTestingModule({
    providers: [
      provideTestAppConfig({ toastDurationMs: 3000 }),
      provideTestTransloco({
        es: { guardado: 'Guardado {{codigo}}', detalle: 'Detalle', fallo: 'Falló' },
        en: { guardado: 'Saved {{codigo}}', detalle: 'Detail', fallo: 'Failed' },
      }),
      { provide: SONNER_TOAST, useValue: sonnerToast },
    ],
  });
  return {
    service: TestBed.inject(ToastService),
    transloco: TestBed.inject(TranslocoService),
    sonnerToast,
  };
}

describe('ToastService', () => {
  it('success traduce la clave y usa la duración de la configuración', () => {
    const { service, sonnerToast } = setup();

    service.success('guardado', { params: { codigo: 'SOL-1' } });

    expect(sonnerToast.success).toHaveBeenCalledWith('Guardado SOL-1', {
      duration: 3000,
      description: undefined,
    });
  });

  it('info y warning se cierran solos después de la duración configurada', () => {
    const { service, sonnerToast } = setup();

    service.info('detalle');
    service.warning('detalle');

    expect(sonnerToast.info).toHaveBeenCalledWith(
      'Detalle',
      expect.objectContaining({ duration: 3000 }),
    );
    expect(sonnerToast.warning).toHaveBeenCalledWith(
      'Detalle',
      expect.objectContaining({ duration: 3000 }),
    );
  });

  it('error permanece hasta que el usuario lo cierra e incluye la descripción traducida', () => {
    const { service, sonnerToast } = setup();

    service.error('fallo', { description: { key: 'detalle' } });

    expect(sonnerToast.error).toHaveBeenCalledWith('Falló', {
      duration: Number.POSITIVE_INFINITY,
      description: 'Detalle',
    });
  });

  it('traduce al idioma activo en el momento de mostrarse', () => {
    const { service, transloco, sonnerToast } = setup();

    transloco.setActiveLang('en');
    service.error('fallo');

    expect(sonnerToast.error).toHaveBeenCalledWith('Failed', expect.anything());
  });
});
