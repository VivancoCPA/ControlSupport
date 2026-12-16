import { TZDate, tz } from '@date-fns/tz';
import { format, isValid, parse } from 'date-fns';

/**
 * Fechas de la interfaz (RNF-11, GUIA_FRONTEND §5): se escriben y se muestran como dd/MM/yyyy
 * (dd/MM/yyyy HH:mm con hora) en ambos idiomas; la API recibe yyyy-MM-dd o ISO 8601 en UTC.
 * Funciones puras: no dependen de la zona horaria del equipo, solo de la que se les pasa.
 */

/** Formato de la hora (24 h). La fecha usa dateFormat de config.json. */
export const FORMATO_HORA = 'HH:mm';

export interface OpcionesFecha {
  /** Formato de la fecha, por ejemplo dd/MM/yyyy (config.json → dateFormat). */
  formatoFecha: string;
  /** Zona horaria en la que el usuario ingresa y ve las horas (config.json → timeZone). */
  zonaHoraria: string;
}

/** Fecha y hora tal como las escribió el usuario (hora de pared en la zona horaria configurada). */
export interface FechaIngresada {
  anio: number;
  /** 1 a 12. */
  mes: number;
  dia: number;
  hora: number;
  minuto: number;
}

const FORMATO_API_FECHA = 'yyyy-MM-dd';
const FORMATO_API_INSTANTE_UTC = "yyyy-MM-dd'T'HH:mm:ss'Z'";
const PATRON_FECHA_API = /^\d{4}-\d{2}-\d{2}$/;

export function formatoDeEntrada(formatoFecha: string, conHora: boolean): string {
  return conHora ? `${formatoFecha} ${FORMATO_HORA}` : formatoFecha;
}

/**
 * Interpreta lo escrito por el usuario. Devuelve null si la fecha u hora no existe (31/02/2027,
 * 25:00) o si el texto no coincide exactamente con el formato (05/03, 5/3/2027).
 */
export function parsearFechaIngresada(
  texto: string,
  formatoFecha: string,
  conHora: boolean,
): FechaIngresada | null {
  const formato = formatoDeEntrada(formatoFecha, conHora);
  const textoLimpio = texto.trim();
  // Se interpreta en UTC solo para leer los componentes sin que intervenga la zona del equipo.
  const fecha = parse(textoLimpio, formato, new Date(), { in: tz('UTC') });
  if (!isValid(fecha) || format(fecha, formato) !== textoLimpio) {
    return null;
  }
  return {
    anio: fecha.getFullYear(),
    mes: fecha.getMonth() + 1,
    dia: fecha.getDate(),
    hora: conHora ? fecha.getHours() : 0,
    minuto: conHora ? fecha.getMinutes() : 0,
  };
}

/**
 * Valor que se envía a la API: yyyy-MM-dd para una fecha sola, o el instante en UTC
 * (yyyy-MM-ddTHH:mm:ssZ) interpretando la hora en la zona horaria configurada.
 * Ejemplo: 11/12/2026 09:00 en America/Lima → 2026-12-11T14:00:00Z.
 */
export function aValorApi(fecha: FechaIngresada, conHora: boolean, zonaHoraria: string): string {
  if (!conHora) {
    return format(new TZDate(fecha.anio, fecha.mes - 1, fecha.dia, 'UTC'), FORMATO_API_FECHA);
  }
  const horaLocal = new TZDate(
    fecha.anio,
    fecha.mes - 1,
    fecha.dia,
    fecha.hora,
    fecha.minuto,
    zonaHoraria,
  );
  return format(horaLocal.withTimeZone('UTC'), FORMATO_API_INSTANTE_UTC);
}

/**
 * Texto para mostrar un valor de la API: una fecha sola (yyyy-MM-dd) se muestra tal cual en
 * formatoFecha; un instante se convierte a la zona horaria configurada y se muestra con la hora.
 * Un valor vacío, nulo o inválido se muestra vacío.
 */
export function desdeValorApi(
  valor: string | null | undefined,
  { formatoFecha, zonaHoraria }: OpcionesFecha,
): string {
  if (!valor) {
    return '';
  }
  if (PATRON_FECHA_API.test(valor)) {
    const fecha = parse(valor, FORMATO_API_FECHA, new Date(), { in: tz('UTC') });
    return isValid(fecha) ? format(fecha, formatoFecha) : '';
  }
  const instante = new TZDate(valor, zonaHoraria);
  return isValid(instante) ? format(instante, formatoDeEntrada(formatoFecha, true)) : '';
}

/** Componentes de un valor de la API, para mostrarlo en el calendario o editarlo. */
export function fechaIngresadaDesdeValorApi(
  valor: string,
  zonaHoraria: string,
): FechaIngresada | null {
  const fecha = PATRON_FECHA_API.test(valor)
    ? parse(valor, FORMATO_API_FECHA, new Date(), { in: tz('UTC') })
    : new TZDate(valor, zonaHoraria);
  if (!isValid(fecha)) {
    return null;
  }
  return {
    anio: fecha.getFullYear(),
    mes: fecha.getMonth() + 1,
    dia: fecha.getDate(),
    hora: fecha.getHours(),
    minuto: fecha.getMinutes(),
  };
}

/** Texto dd/MM/yyyy[ HH:mm] de una fecha ingresada (por ejemplo, la elegida en el calendario). */
export function formatearFechaIngresada(
  fecha: FechaIngresada,
  formatoFecha: string,
  conHora: boolean,
): string {
  const comoFecha = new TZDate(
    fecha.anio,
    fecha.mes - 1,
    fecha.dia,
    fecha.hora,
    fecha.minuto,
    'UTC',
  );
  return format(comoFecha, formatoDeEntrada(formatoFecha, conHora));
}

/**
 * Máscara de escritura: conserva solo los dígitos y agrega los separadores del formato a medida que
 * se escribe. Ejemplo con dd/MM/yyyy HH:mm: "111220260900" → "11/12/2026 09:00".
 */
export function aplicarMascara(texto: string, formato: string): string {
  const digitos = texto.replace(/\D/g, '');
  let resultado = '';
  let indiceDigito = 0;
  for (const caracterFormato of formato) {
    if (indiceDigito >= digitos.length) {
      break;
    }
    const esPosicionDeDigito = /[a-zA-Z]/.test(caracterFormato);
    resultado += esPosicionDeDigito ? digitos[indiceDigito++] : caracterFormato;
  }
  return resultado;
}

/**
 * Instante UTC en que empieza un día (yyyy-MM-dd) en la zona horaria configurada, más diasDespues días.
 * Sirve para filtrar por días: desde = inicio del primer día; hasta = inicio del día siguiente al último.
 * Ejemplo: 2026-12-11 en America/Lima → 2026-12-11T05:00:00.000Z (con diasDespues 1 → 2026-12-12T05:00:00.000Z).
 */
export function inicioDelDiaEnUtc(fechaApi: string, zonaHoraria: string, diasDespues = 0): string {
  const [anio, mes, dia] = fechaApi.split('-').map(Number);
  const inicio = new TZDate(anio, mes - 1, dia + diasDespues, zonaHoraria);
  return new Date(inicio.getTime()).toISOString();
}
