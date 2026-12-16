import type { BrnCalendarI18n } from '@spartan-ng/brain/calendar';

type DoceTextos = ReturnType<BrnCalendarI18n['months']>;

/**
 * Textos del calendario de spartan en el idioma activo: nombres de meses y días con Intl y
 * etiquetas de los botones con las claves de i18n. La semana empieza el lunes (Perú).
 */
export function crearCalendarioI18n(
  idioma: string,
  traducir: (clave: string) => string,
): Partial<BrnCalendarI18n> {
  const nombreMesCorto = new Intl.DateTimeFormat(idioma, { month: 'short' });
  const nombreDiaCorto = new Intl.DateTimeFormat(idioma, { weekday: 'short' });
  const nombreDiaLargo = new Intl.DateTimeFormat(idioma, { weekday: 'long' });
  const mesYAnio = new Intl.DateTimeFormat(idioma, { month: 'long', year: 'numeric' });
  // 4 de enero de 2026 fue domingo: índice 0 = domingo, como espera el calendario.
  const diaDeLaSemana = (indice: number) => new Date(2026, 0, 4 + indice);
  const mesDelAnio = (mes: number) => new Date(2000, mes, 1);
  const meses = Array.from({ length: 12 }, (_, mes) =>
    nombreMesCorto.format(mesDelAnio(mes)),
  ) as DoceTextos;

  return {
    formatWeekdayName: (indice) => nombreDiaCorto.format(diaDeLaSemana(indice)),
    labelWeekday: (indice) => nombreDiaLargo.format(diaDeLaSemana(indice)),
    formatHeader: (mes, anio) => mesYAnio.format(new Date(anio, mes, 1)),
    formatMonth: (mes) => meses[mes],
    formatYear: (anio) => String(anio),
    months: () => meses,
    labelPrevious: () => traducir('fechas.mesAnterior'),
    labelNext: () => traducir('fechas.mesSiguiente'),
    firstDayOfWeek: () => 1,
  };
}
