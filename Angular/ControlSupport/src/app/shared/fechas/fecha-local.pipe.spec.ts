import { TestBed } from '@angular/core/testing';
import { provideTestAppConfig } from '../../core/config/app-config.testing';
import { FechaLocalPipe } from './fecha-local.pipe';

function createPipe(dateFormat = 'dd/MM/yyyy'): FechaLocalPipe {
  TestBed.configureTestingModule({
    providers: [provideTestAppConfig({ dateFormat, timeZone: 'America/Lima' }), FechaLocalPipe],
  });
  return TestBed.inject(FechaLocalPipe);
}

describe('FechaLocalPipe', () => {
  it('muestra una fecha sola como dd/MM/yyyy', () => {
    expect(createPipe().transform('2026-12-11')).toBe('11/12/2026');
  });

  it('muestra un instante UTC en hora de Lima con dd/MM/yyyy HH:mm', () => {
    expect(createPipe().transform('2026-12-12T03:30:00Z')).toBe('11/12/2026 22:30');
  });

  it.each([null, undefined])('muestra vacío para %s', (valor) => {
    expect(createPipe().transform(valor)).toBe('');
  });

  it('toma el formato de fecha de la configuración', () => {
    expect(createPipe('dd.MM.yyyy').transform('2026-12-11')).toBe('11.12.2026');
  });
});
