import { Pipe, PipeTransform, inject } from '@angular/core';
import { AppConfigService } from '../../core/config/app-config.service';
import { desdeValorApi } from './fechas';

/**
 * Muestra una fecha de la API como dd/MM/yyyy (fecha sola) o dd/MM/yyyy HH:mm en la zona horaria
 * configurada (instante). Reemplaza a DatePipe en toda la aplicación (GUIA_FRONTEND §5).
 * Uso: {{ solicitud.fechaCreacion | fechaLocal }}
 */
@Pipe({ name: 'fechaLocal' })
export class FechaLocalPipe implements PipeTransform {
  private readonly appConfig = inject(AppConfigService);

  transform(valor: string | null | undefined): string {
    const { dateFormat, timeZone } = this.appConfig.value;
    return desdeValorApi(valor, { formatoFecha: dateFormat, zonaHoraria: timeZone });
  }
}
