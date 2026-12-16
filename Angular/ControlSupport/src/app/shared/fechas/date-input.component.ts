import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  effect,
  forwardRef,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import {
  ControlValueAccessor,
  NG_VALIDATORS,
  NG_VALUE_ACCESSOR,
  ValidationErrors,
  Validator,
} from '@angular/forms';
import { TranslocoPipe, TranslocoService } from '@jsverse/transloco';
import { NgIcon, provideIcons } from '@ng-icons/core';
import { lucideCalendar } from '@ng-icons/lucide';
import { injectBrnCalendarI18n } from '@spartan-ng/brain/calendar';
import type { BrnOverlayState } from '@spartan-ng/brain/overlay';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmCalendar } from '@spartan-ng/helm/calendar';
import { HlmInput } from '@spartan-ng/helm/input';
import { HlmPopoverImports } from '@spartan-ng/helm/popover';
import { AppConfigService } from '../../core/config/app-config.service';
import { LanguageService } from '../../core/idioma/idioma.service';
import { crearCalendarioI18n } from './calendario-i18n';
import {
  FechaIngresada,
  aValorApi,
  aplicarMascara,
  fechaIngresadaDesdeValorApi,
  formatearFechaIngresada,
  formatoDeEntrada,
  parsearFechaIngresada,
} from './fechas';

let siguienteId = 0;

/**
 * Campo de fecha (o fecha y hora) en formato dd/MM/yyyy [HH:mm] con un calendario
 * (RNF-11, HU-UI-03, GUIA_FRONTEND §5).
 *
 * El valor del control es el que espera la API: 'yyyy-MM-dd', o el instante en UTC
 * 'yyyy-MM-ddTHH:mm:ssZ' (la hora se interpreta en la zona horaria de config.json), o null.
 * Una fecha inexistente o incompleta deja el control con el error { fechaInvalida: true } y muestra
 * el mensaje debajo del campo cuando el usuario lo deja.
 *
 * Uso: <app-date-input formControlName="fechaDevolucion" inputId="fecha-devolucion" conHora />
 */
@Component({
  selector: 'app-date-input',
  imports: [TranslocoPipe, NgIcon, HlmInput, HlmButton, HlmCalendar, HlmPopoverImports],
  providers: [
    { provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => DateInputComponent), multi: true },
    { provide: NG_VALIDATORS, useExisting: forwardRef(() => DateInputComponent), multi: true },
  ],
  viewProviders: [provideIcons({ lucideCalendar })],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'block' },
  template: `
    <div class="flex gap-2">
      <input
        hlmInput
        type="text"
        inputmode="numeric"
        autocomplete="off"
        [id]="inputId()"
        [value]="text()"
        [placeholder]="
          (conHora() ? 'fechas.placeholderFechaHora' : 'fechas.placeholderFecha') | transloco
        "
        [disabled]="disabled()"
        [attr.aria-invalid]="showError() ? true : null"
        [attr.aria-describedby]="showError() ? errorId : null"
        (input)="onTextInput($event)"
        (blur)="markAsTouched()"
      />
      <hlm-popover
        align="end"
        sideOffset="5"
        [state]="calendarState()"
        (stateChanged)="onCalendarStateChange($event)"
      >
        <button
          hlmBtn
          hlmPopoverTrigger
          type="button"
          variant="outline"
          size="icon"
          [disabled]="disabled()"
          [attr.aria-label]="'fechas.abrirCalendario' | transloco"
        >
          <ng-icon name="lucideCalendar" />
        </button>
        <hlm-popover-content class="w-fit p-0" *hlmPopoverPortal="let ctx">
          <hlm-calendar
            [date]="calendarDate()"
            [defaultFocusedDate]="calendarDate() ?? today"
            (dateChange)="onCalendarDateChange($event)"
          />
        </hlm-popover-content>
      </hlm-popover>
    </div>
    @if (showError()) {
      <p class="mt-1 text-sm text-destructive" [id]="errorId">
        {{ 'fechas.invalida' | transloco }}
      </p>
    }
  `,
})
export class DateInputComponent implements ControlValueAccessor, Validator {
  private readonly appConfig = inject(AppConfigService);

  /** Si es true, el campo pide fecha y hora (dd/MM/yyyy HH:mm). */
  readonly conHora = input(false, { transform: booleanAttribute });
  /** id del <input>, para asociarlo con su <label for="...">. */
  readonly inputId = input(`app-date-input-${siguienteId++}`);

  protected readonly errorId = `app-date-input-error-${siguienteId++}`;
  protected readonly today = new Date();
  protected readonly text = signal('');
  protected readonly enteredDate = signal<FechaIngresada | null>(null);
  protected readonly disabled = signal(false);
  protected readonly calendarState = signal<BrnOverlayState | null>(null);
  private readonly touched = signal(false);

  /** El texto no está vacío pero no es una fecha válida. */
  private readonly textIsInvalid = computed(
    () => this.text().trim() !== '' && this.enteredDate() === null,
  );
  protected readonly showError = computed(() => this.touched() && this.textIsInvalid());

  /** Fecha para el calendario (Date local a medianoche, como espera su adaptador nativo). */
  protected readonly calendarDate = computed(() => {
    const date = this.enteredDate();
    return date ? new Date(date.anio, date.mes - 1, date.dia) : undefined;
  });

  private notifyChange: (value: string | null) => void = () => undefined;
  private notifyTouched: () => void = () => undefined;

  constructor() {
    // Textos del calendario en el idioma activo (meses, días y etiquetas de los botones).
    const calendarI18n = injectBrnCalendarI18n();
    const transloco = inject(TranslocoService);
    const languageService = inject(LanguageService);
    effect(() => {
      const language = languageService.activeLanguage();
      // untracked: use() lee y escribe la misma signal; sin esto el effect se repetiría sin fin.
      untracked(() =>
        calendarI18n.use(crearCalendarioI18n(language, (key) => transloco.translate(key))),
      );
    });
  }

  writeValue(value: string | null | undefined): void {
    const date = value ? fechaIngresadaDesdeValorApi(value, this.appConfig.value.timeZone) : null;
    this.enteredDate.set(date);
    this.text.set(date ? formatearFechaIngresada(date, this.dateFormat, this.conHora()) : '');
  }

  registerOnChange(onChange: (value: string | null) => void): void {
    this.notifyChange = onChange;
  }

  registerOnTouched(onTouched: () => void): void {
    this.notifyTouched = onTouched;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  validate(): ValidationErrors | null {
    return this.textIsInvalid() ? { fechaInvalida: true } : null;
  }

  protected onTextInput(event: Event): void {
    const inputElement = event.target as HTMLInputElement;
    // Al escribir se agregan los separadores; al borrar se respeta lo que dejó el usuario.
    const isInsertion = (event as InputEvent).inputType?.startsWith('insert') ?? true;
    const text = isInsertion
      ? aplicarMascara(inputElement.value, formatoDeEntrada(this.dateFormat, this.conHora()))
      : inputElement.value;
    inputElement.value = text;
    this.updateFromText(text);
  }

  protected markAsTouched(): void {
    this.touched.set(true);
    this.notifyTouched();
  }

  protected onCalendarStateChange(state: BrnOverlayState): void {
    this.calendarState.set(state);
    if (state === 'closed') {
      this.markAsTouched();
    }
  }

  /** Al elegir un día se conserva la hora ya escrita (o 00:00). */
  protected onCalendarDateChange(day: Date | undefined): void {
    if (!day) {
      return;
    }
    const previousDate = this.enteredDate();
    const date: FechaIngresada = {
      anio: day.getFullYear(),
      mes: day.getMonth() + 1,
      dia: day.getDate(),
      hora: previousDate?.hora ?? 0,
      minuto: previousDate?.minuto ?? 0,
    };
    this.updateFromText(formatearFechaIngresada(date, this.dateFormat, this.conHora()));
    this.calendarState.set('closed');
  }

  private updateFromText(text: string): void {
    const date = parsearFechaIngresada(text, this.dateFormat, this.conHora());
    this.text.set(text);
    this.enteredDate.set(date);
    const apiValue = date ? aValorApi(date, this.conHora(), this.appConfig.value.timeZone) : null;
    this.notifyChange(apiValue);
  }

  private get dateFormat(): string {
    return this.appConfig.value.dateFormat;
  }
}
