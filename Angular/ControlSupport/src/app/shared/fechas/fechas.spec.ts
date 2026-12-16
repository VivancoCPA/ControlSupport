import {
  inicioDelDiaEnUtc,
  aValorApi,
  aplicarMascara,
  desdeValorApi,
  fechaIngresadaDesdeValorApi,
  formatearFechaIngresada,
  parsearFechaIngresada,
} from './fechas';

const FORMATO = 'dd/MM/yyyy';
const LIMA = 'America/Lima';
const opciones = { formatoFecha: FORMATO, zonaHoraria: LIMA };

describe('parsearFechaIngresada', () => {
  it('acepta una fecha válida', () => {
    expect(parsearFechaIngresada('05/03/2027', FORMATO, false)).toEqual({
      anio: 2027,
      mes: 3,
      dia: 5,
      hora: 0,
      minuto: 0,
    });
  });

  it.each(['31/02/2027', '05/03', '5/3/2027', '29/02/2027', '05/03/27', '', 'abc'])(
    'rechaza la fecha inexistente o incompleta %s',
    (texto) => {
      expect(parsearFechaIngresada(texto, FORMATO, false)).toBeNull();
    },
  );

  it('acepta el 29/02 de un año bisiesto', () => {
    expect(parsearFechaIngresada('29/02/2028', FORMATO, false)).not.toBeNull();
  });

  it('acepta fecha y hora en 24 h', () => {
    expect(parsearFechaIngresada('11/12/2026 21:45', FORMATO, true)).toEqual({
      anio: 2026,
      mes: 12,
      dia: 11,
      hora: 21,
      minuto: 45,
    });
  });

  it.each(['11/12/2026 25:00', '11/12/2026 09:60', '11/12/2026', '11/12/2026 9:00'])(
    'rechaza la fecha y hora inválida %s',
    (texto) => {
      expect(parsearFechaIngresada(texto, FORMATO, true)).toBeNull();
    },
  );
});

describe('aValorApi', () => {
  it('convierte fecha y hora de Lima a ISO 8601 en UTC', () => {
    const fecha = parsearFechaIngresada('11/12/2026 09:00', FORMATO, true);

    expect(fecha && aValorApi(fecha, true, LIMA)).toBe('2026-12-11T14:00:00Z');
  });

  it('cambia de día cuando la hora de Lima pasa la medianoche UTC', () => {
    const fecha = parsearFechaIngresada('11/12/2026 22:30', FORMATO, true);

    expect(fecha && aValorApi(fecha, true, LIMA)).toBe('2026-12-12T03:30:00Z');
  });

  it('envía una fecha sola como yyyy-MM-dd', () => {
    const fecha = parsearFechaIngresada('11/12/2026', FORMATO, false);

    expect(fecha && aValorApi(fecha, false, LIMA)).toBe('2026-12-11');
  });
});

describe('desdeValorApi', () => {
  it('muestra un instante UTC en hora de Lima', () => {
    expect(desdeValorApi('2026-12-11T14:00:00Z', opciones)).toBe('11/12/2026 09:00');
  });

  it('muestra el día de Lima aunque en UTC ya sea el día siguiente', () => {
    expect(desdeValorApi('2026-12-12T03:30:00Z', opciones)).toBe('11/12/2026 22:30');
  });

  it('muestra una fecha sola sin convertir de zona horaria', () => {
    expect(desdeValorApi('2026-12-11', opciones)).toBe('11/12/2026');
  });

  it.each([null, undefined, '', 'no-es-fecha'])('muestra vacío para %s', (valor) => {
    expect(desdeValorApi(valor, opciones)).toBe('');
  });
});

describe('fechaIngresadaDesdeValorApi y formatearFechaIngresada', () => {
  it('recuperan la hora de Lima de un instante UTC', () => {
    const fecha = fechaIngresadaDesdeValorApi('2026-12-11T14:00:00Z', LIMA);

    expect(fecha && formatearFechaIngresada(fecha, FORMATO, true)).toBe('11/12/2026 09:00');
  });

  it('recuperan una fecha sola', () => {
    const fecha = fechaIngresadaDesdeValorApi('2027-03-05', LIMA);

    expect(fecha && formatearFechaIngresada(fecha, FORMATO, false)).toBe('05/03/2027');
  });
});

describe('aplicarMascara', () => {
  it.each([
    ['05', '05'],
    ['050', '05/0'],
    ['05032027', '05/03/2027'],
    ['05/03/2027', '05/03/2027'],
    ['050320279999', '05/03/2027'],
  ])('con dd/MM/yyyy convierte %s en %s', (texto, esperado) => {
    expect(aplicarMascara(texto, 'dd/MM/yyyy')).toBe(esperado);
  });

  it('agrega el espacio y los dos puntos de la hora', () => {
    expect(aplicarMascara('111220260900', 'dd/MM/yyyy HH:mm')).toBe('11/12/2026 09:00');
  });
});

describe('inicioDelDiaEnUtc', () => {
  it('da las 00:00 de Lima del día en UTC', () => {
    expect(inicioDelDiaEnUtc('2026-12-11', 'America/Lima')).toBe('2026-12-11T05:00:00.000Z');
  });

  it('con un día después cruza el fin de mes y de año', () => {
    expect(inicioDelDiaEnUtc('2026-12-31', 'America/Lima', 1)).toBe('2027-01-01T05:00:00.000Z');
  });
});
