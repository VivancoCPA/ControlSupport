import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmSelectImports } from '@spartan-ng/helm/select';
import { HlmSheet, HlmSheetImports } from '@spartan-ng/helm/sheet';
import { HlmTableImports } from '@spartan-ng/helm/table';
import { AppConfigService } from '../../../core/config/app-config.service';
import { DateInputComponent } from '../../../shared/fechas/date-input.component';
import { FechaLocalPipe } from '../../../shared/fechas/fecha-local.pipe';
import { inicioDelDiaEnUtc } from '../../../shared/fechas/fechas';
import {
  ACCIONES_AUDITORIA,
  AuditoriaApi,
  AuditoriaDetalle,
  FiltrosAuditoria,
  PaginaAuditoria,
} from '../auditoria.api';
import { AuditoriaDetalleComponent } from '../components/auditoria-detalle.component';

/**
 * Consulta de la auditoría (spec auditoria; design D10): filtros por días, usuario, acción y tipo de
 * entidad; tabla paginada y detalle en un panel lateral. Los errores de la API los muestra el interceptor
 * como toast y los filtros quedan como estaban.
 */
@Component({
  selector: 'app-auditoria-page',
  imports: [
    ReactiveFormsModule,
    TranslocoPipe,
    HlmButton,
    HlmInput,
    HlmFieldImports,
    HlmSelectImports,
    HlmSheetImports,
    HlmTableImports,
    DateInputComponent,
    FechaLocalPipe,
    AuditoriaDetalleComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1 class="text-xl font-medium text-foreground">{{ 'auditoria.titulo' | transloco }}</h1>

    <form
      class="mt-6 grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-5"
      [formGroup]="filtros"
      (ngSubmit)="aplicar()"
      novalidate
    >
      <div hlmField>
        <label hlmFieldLabel for="auditoria-desde">{{
          'auditoria.filtros.desde' | transloco
        }}</label>
        <app-date-input inputId="auditoria-desde" formControlName="desde" />
      </div>
      <div hlmField>
        <label hlmFieldLabel for="auditoria-hasta">{{
          'auditoria.filtros.hasta' | transloco
        }}</label>
        <app-date-input inputId="auditoria-hasta" formControlName="hasta" />
      </div>
      <div hlmField>
        <label hlmFieldLabel for="auditoria-usuario">{{
          'auditoria.filtros.usuario' | transloco
        }}</label>
        <input hlmInput id="auditoria-usuario" formControlName="usuario" autocomplete="off" />
      </div>
      <div hlmField>
        <label hlmFieldLabel for="auditoria-accion">{{
          'auditoria.filtros.accion' | transloco
        }}</label>
        <hlm-select formControlName="accion" [itemToString]="etiquetaAccion">
          <!-- Misma altura que los inputs (44 px, GUIA_FRONTEND §3). -->
          <hlm-select-trigger class="w-full data-[size=default]:h-11" buttonId="auditoria-accion">
            <hlm-select-value [placeholder]="'auditoria.filtros.todas' | transloco" />
          </hlm-select-trigger>
          <hlm-select-content *hlmSelectPortal>
            <hlm-select-group>
              <hlm-select-item [value]="null">{{
                'auditoria.filtros.todas' | transloco
              }}</hlm-select-item>
              @for (accion of acciones; track accion) {
                <hlm-select-item [value]="accion">{{
                  'auditoria.acciones.' + accion | transloco
                }}</hlm-select-item>
              }
            </hlm-select-group>
          </hlm-select-content>
        </hlm-select>
      </div>
      <div hlmField>
        <label hlmFieldLabel for="auditoria-entidad">{{
          'auditoria.filtros.entidadTipo' | transloco
        }}</label>
        <input hlmInput id="auditoria-entidad" formControlName="entidadTipo" autocomplete="off" />
      </div>
      <div class="flex gap-2 sm:col-span-2 lg:col-span-5">
        <button hlmBtn type="submit" [disabled]="cargando()">
          {{ 'auditoria.filtros.aplicar' | transloco }}
        </button>
        <button hlmBtn variant="outline" type="button" (click)="limpiar()">
          {{ 'auditoria.filtros.limpiar' | transloco }}
        </button>
      </div>
    </form>

    @if (pagina(); as resultado) {
      @if (resultado.items.length === 0) {
        <p class="mt-6 text-muted-foreground" data-testid="sin-resultados">
          {{ 'auditoria.vacio' | transloco }}
        </p>
      } @else {
        <div hlmTableContainer class="mt-6 rounded-lg border border-border">
          <table hlmTable>
            <thead hlmTHead>
              <tr hlmTr>
                <th hlmTh>{{ 'auditoria.columnas.fecha' | transloco }}</th>
                <th hlmTh>{{ 'auditoria.columnas.usuario' | transloco }}</th>
                <th hlmTh>{{ 'auditoria.columnas.accion' | transloco }}</th>
                <th hlmTh>{{ 'auditoria.columnas.entidad' | transloco }}</th>
                <th hlmTh>{{ 'auditoria.columnas.ip' | transloco }}</th>
                <th hlmTh>{{ 'auditoria.columnas.origen' | transloco }}</th>
              </tr>
            </thead>
            <tbody hlmTBody>
              @for (item of resultado.items; track item.id) {
                <tr
                  hlmTr
                  class="cursor-pointer"
                  tabindex="0"
                  (click)="verDetalle(item.id)"
                  (keydown.enter)="verDetalle(item.id)"
                >
                  <td hlmTd>{{ item.fechaHora | fechaLocal }}</td>
                  <td hlmTd>
                    {{
                      item.usuarioNombre ??
                        item.usuarioEmail ??
                        ('auditoria.detalle.sinUsuario' | transloco)
                    }}
                  </td>
                  <td hlmTd>{{ 'auditoria.acciones.' + item.accion | transloco }}</td>
                  <td hlmTd>{{ item.entidadTipo }}</td>
                  <td hlmTd>{{ item.ip ?? '—' }}</td>
                  <td hlmTd>{{ 'auditoria.origenes.' + item.origen | transloco }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>

        <div class="mt-4 flex flex-wrap items-center justify-between gap-2 text-sm">
          <span class="text-muted-foreground" data-testid="resumen">{{
            'auditoria.paginacion.resumen' | transloco: resumen()
          }}</span>
          <div class="flex gap-2">
            <button
              hlmBtn
              variant="outline"
              type="button"
              [disabled]="cargando() || !hayAnterior()"
              (click)="irAPagina(numeroPagina() - 1)"
            >
              {{ 'auditoria.paginacion.anterior' | transloco }}
            </button>
            <button
              hlmBtn
              variant="outline"
              type="button"
              [disabled]="cargando() || !haySiguiente()"
              (click)="irAPagina(numeroPagina() + 1)"
            >
              {{ 'auditoria.paginacion.siguiente' | transloco }}
            </button>
          </div>
        </div>
      }
    }

    <hlm-sheet side="right">
      <hlm-sheet-content
        *hlmSheetPortal="let ctx"
        class="w-full overflow-y-auto p-6 sm:max-w-xl"
        [closeLabel]="'common.actions.close' | transloco"
      >
        <h2 hlmSheetTitle class="mb-4 text-lg font-medium">
          {{ 'auditoria.detalle.titulo' | transloco }}
        </h2>
        @if (detalle(); as registro) {
          <app-auditoria-detalle [detalle]="registro" />
        }
      </hlm-sheet-content>
    </hlm-sheet>
  `,
})
export class AuditoriaPage {
  private readonly api = inject(AuditoriaApi);
  private readonly appConfig = inject(AppConfigService);
  private readonly transloco = inject(TranslocoService);
  private readonly panelDetalle = viewChild.required(HlmSheet);
  private readonly idiomaActivo = toSignal(this.transloco.langChanges$);

  protected readonly acciones = ACCIONES_AUDITORIA;
  protected readonly filtros = new FormGroup({
    desde: new FormControl<string | null>(null),
    hasta: new FormControl<string | null>(null),
    usuario: new FormControl('', { nonNullable: true }),
    accion: new FormControl<string | null>(null),
    entidadTipo: new FormControl('', { nonNullable: true }),
  });

  protected readonly pagina = signal<PaginaAuditoria | null>(null);
  protected readonly detalle = signal<AuditoriaDetalle | null>(null);
  protected readonly cargando = signal(false);
  /** Filtros de la última búsqueda: la paginación los conserva aunque el formulario cambie. */
  private filtrosAplicados: FiltrosAuditoria = {};

  protected readonly numeroPagina = computed(() => Number(this.pagina()?.pagina ?? 1));
  private readonly tamano = computed(() => Number(this.pagina()?.tamano ?? 0));
  private readonly total = computed(() => Number(this.pagina()?.total ?? 0));
  protected readonly hayAnterior = computed(() => this.numeroPagina() > 1);
  protected readonly haySiguiente = computed(
    () => this.numeroPagina() * this.tamano() < this.total(),
  );
  protected readonly resumen = computed(() => {
    const inicio = (this.numeroPagina() - 1) * this.tamano() + 1;
    const cantidad = this.pagina()?.items.length ?? 0;
    return { desde: inicio, hasta: inicio + cantidad - 1, total: this.total() };
  });

  /** Texto de la acción elegida en el select (se recalcula al cambiar de idioma). */
  protected readonly etiquetaAccion = (accion: string | null): string => {
    this.idiomaActivo();
    return accion ? this.transloco.translate(`auditoria.acciones.${accion}`) : '';
  };

  constructor() {
    this.buscar({}, 1);
  }

  protected aplicar(): void {
    if (this.filtros.invalid) {
      this.filtros.markAllAsTouched();
      return;
    }
    this.buscar(this.leerFiltros(), 1);
  }

  protected limpiar(): void {
    this.filtros.reset();
    this.buscar({}, 1);
  }

  protected irAPagina(numero: number): void {
    this.buscar(this.filtrosAplicados, numero);
  }

  protected verDetalle(id: string): void {
    this.api.get(id).subscribe((registro) => {
      this.detalle.set(registro);
      this.panelDetalle().open();
    });
  }

  private buscar(filtros: FiltrosAuditoria, numero: number): void {
    this.cargando.set(true);
    this.api.list(filtros, numero).subscribe({
      next: (resultado) => {
        this.filtrosAplicados = filtros;
        this.pagina.set(resultado);
        this.cargando.set(false);
      },
      // El interceptor ya mostró el error; se conservan los filtros y el último resultado.
      error: () => this.cargando.set(false),
    });
  }

  /** Los días elegidos son de Lima: desde = 00:00 del primero; hasta = 00:00 del día siguiente al último. */
  private leerFiltros(): FiltrosAuditoria {
    const { desde, hasta, usuario, accion, entidadTipo } = this.filtros.getRawValue();
    const zonaHoraria = this.appConfig.value.timeZone;
    return {
      desde: desde ? inicioDelDiaEnUtc(desde, zonaHoraria) : undefined,
      hasta: hasta ? inicioDelDiaEnUtc(hasta, zonaHoraria, 1) : undefined,
      usuario: usuario.trim() || undefined,
      accion: accion ?? undefined,
      entidadTipo: entidadTipo.trim() || undefined,
    };
  }
}
