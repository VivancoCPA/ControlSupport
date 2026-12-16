import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslocoPipe } from '@jsverse/transloco';
import { HlmTableImports } from '@spartan-ng/helm/table';
import { FechaLocalPipe } from '../../../shared/fechas/fecha-local.pipe';
import { AuditoriaDetalle } from '../auditoria.api';

/** Valor que la API guarda en lugar de un dato sensible (ReglasAuditoria.ValorSensible). */
const VALOR_SENSIBLE = '***';

interface FilaCambio {
  campo: string;
  antes: string | null;
  despues: string | null;
  antesSensible: boolean;
  despuesSensible: boolean;
}

/**
 * Detalle de un registro de auditoría: datos generales y una tabla campo / antes / después. Un dato
 * sensible ("***") se muestra como "cambiado", sin su valor.
 */
@Component({
  selector: 'app-auditoria-detalle',
  imports: [TranslocoPipe, HlmTableImports, FechaLocalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let registro = detalle();
    <dl class="grid grid-cols-[auto_1fr] gap-x-4 gap-y-2 text-sm">
      <dt class="text-muted-foreground">{{ 'auditoria.columnas.fecha' | transloco }}</dt>
      <dd>{{ registro.fechaHora | fechaLocal }}</dd>
      <dt class="text-muted-foreground">{{ 'auditoria.columnas.usuario' | transloco }}</dt>
      <dd class="break-all">
        {{
          registro.usuarioNombre ??
            registro.usuarioEmail ??
            ('auditoria.detalle.sinUsuario' | transloco)
        }}
        @if (registro.usuarioNombre && registro.usuarioEmail) {
          <span class="block text-muted-foreground">{{ registro.usuarioEmail }}</span>
        }
      </dd>
      <dt class="text-muted-foreground">{{ 'auditoria.columnas.accion' | transloco }}</dt>
      <dd>{{ 'auditoria.acciones.' + registro.accion | transloco }}</dd>
      <dt class="text-muted-foreground">{{ 'auditoria.columnas.entidad' | transloco }}</dt>
      <dd class="break-all">
        {{ registro.entidadTipo }}
        @if (registro.entidadId) {
          <span class="block text-muted-foreground">{{ registro.entidadId }}</span>
        }
      </dd>
      <dt class="text-muted-foreground">{{ 'auditoria.columnas.ip' | transloco }}</dt>
      <dd>{{ registro.ip ?? '—' }}</dd>
      <dt class="text-muted-foreground">{{ 'auditoria.columnas.origen' | transloco }}</dt>
      <dd>{{ 'auditoria.origenes.' + registro.origen | transloco }}</dd>
    </dl>

    <div hlmTableContainer class="mt-6">
      <table hlmTable data-testid="cambios">
        <thead hlmTHead>
          <tr hlmTr>
            <th hlmTh>{{ 'auditoria.detalle.campo' | transloco }}</th>
            <th hlmTh>{{ 'auditoria.detalle.antes' | transloco }}</th>
            <th hlmTh>{{ 'auditoria.detalle.despues' | transloco }}</th>
          </tr>
        </thead>
        <tbody hlmTBody>
          @for (fila of filas(); track fila.campo) {
            <tr hlmTr>
              <td hlmTd class="font-medium">{{ fila.campo }}</td>
              <td hlmTd class="break-all whitespace-normal">
                {{
                  fila.antesSensible
                    ? ('auditoria.detalle.sensible' | transloco)
                    : (fila.antes ?? '—')
                }}
              </td>
              <td hlmTd class="break-all whitespace-normal">
                {{
                  fila.despuesSensible
                    ? ('auditoria.detalle.sensible' | transloco)
                    : (fila.despues ?? '—')
                }}
              </td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class AuditoriaDetalleComponent {
  readonly detalle = input.required<AuditoriaDetalle>();

  protected readonly filas = computed<FilaCambio[]>(() => {
    const antes = comoObjeto(this.detalle().datosAntes);
    const despues = comoObjeto(this.detalle().datosDespues);
    const campos = [...new Set([...Object.keys(antes), ...Object.keys(despues)])];
    return campos.map((campo) => ({
      campo,
      antes: comoTexto(antes[campo]),
      despues: comoTexto(despues[campo]),
      antesSensible: antes[campo] === VALOR_SENSIBLE,
      despuesSensible: despues[campo] === VALOR_SENSIBLE,
    }));
  });
}

function comoObjeto(datos: unknown): Record<string, unknown> {
  return datos && typeof datos === 'object' && !Array.isArray(datos)
    ? (datos as Record<string, unknown>)
    : {};
}

function comoTexto(valor: unknown): string | null {
  if (valor === undefined || valor === null) {
    return null;
  }
  return typeof valor === 'string' ? valor : JSON.stringify(valor);
}
