import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { provideTestAppConfig } from '../../core/config/app-config.testing';
import { LanguageService } from '../../core/idioma/idioma.service';
import { provideTestTransloco } from '../../core/idioma/transloco.testing';
import { DateInputComponent } from './date-input.component';

@Component({
  imports: [ReactiveFormsModule, DateInputComponent],
  template: `
    <app-date-input [formControl]="fecha" inputId="fecha" />
    <app-date-input [formControl]="fechaHora" inputId="fecha-hora" conHora />
  `,
})
class HostComponent {
  readonly fecha = new FormControl<string | null>(null);
  readonly fechaHora = new FormControl<string | null>(null);
}

const TRANSLATIONS = {
  es: {
    'fechas.invalida': 'Fecha inválida',
    'fechas.abrirCalendario': 'Abrir calendario',
    'fechas.placeholderFecha': 'dd/mm/aaaa',
    'fechas.placeholderFechaHora': 'dd/mm/aaaa hh:mm',
    'fechas.mesAnterior': 'Mes anterior',
    'fechas.mesSiguiente': 'Mes siguiente',
  },
  en: {
    'fechas.invalida': 'Invalid date',
    'fechas.abrirCalendario': 'Open calendar',
    'fechas.placeholderFecha': 'dd/mm/yyyy',
    'fechas.placeholderFechaHora': 'dd/mm/yyyy hh:mm',
    'fechas.mesAnterior': 'Previous month',
    'fechas.mesSiguiente': 'Next month',
  },
};

async function setup(): Promise<ComponentFixture<HostComponent>> {
  TestBed.configureTestingModule({
    imports: [HostComponent],
    providers: [provideTestAppConfig(), provideTestTransloco(TRANSLATIONS)],
  });
  const fixture = TestBed.createComponent(HostComponent);
  await fixture.whenStable();
  return fixture;
}

function inputOf(fixture: ComponentFixture<HostComponent>, id: string): HTMLInputElement {
  return (fixture.nativeElement as HTMLElement).querySelector(`#${id}`) as HTMLInputElement;
}

async function type(fixture: ComponentFixture<HostComponent>, id: string, text: string) {
  const input = inputOf(fixture, id);
  input.value = text;
  input.dispatchEvent(new InputEvent('input', { inputType: 'insertText', data: text }));
  input.dispatchEvent(new Event('blur'));
  await fixture.whenStable();
}

function errorText(fixture: ComponentFixture<HostComponent>): string | undefined {
  return (fixture.nativeElement as HTMLElement)
    .querySelector('p.text-destructive')
    ?.textContent?.trim();
}

describe('DateInputComponent', () => {
  it('una fecha válida deja el control válido con el valor yyyy-MM-dd', async () => {
    const fixture = await setup();

    await type(fixture, 'fecha', '05/03/2027');

    expect(fixture.componentInstance.fecha.value).toBe('2027-03-05');
    expect(fixture.componentInstance.fecha.valid).toBe(true);
    expect(inputOf(fixture, 'fecha').value).toBe('05/03/2027');
    expect(errorText(fixture)).toBeUndefined();
  });

  it('agrega los separadores al escribir solo dígitos', async () => {
    const fixture = await setup();

    await type(fixture, 'fecha', '05032027');

    expect(inputOf(fixture, 'fecha').value).toBe('05/03/2027');
    expect(fixture.componentInstance.fecha.value).toBe('2027-03-05');
  });

  it('una fecha inexistente marca el error y muestra el mensaje bajo el campo', async () => {
    const fixture = await setup();

    await type(fixture, 'fecha', '31/02/2027');

    expect(fixture.componentInstance.fecha.errors).toEqual({ fechaInvalida: true });
    expect(fixture.componentInstance.fecha.value).toBeNull();
    expect(errorText(fixture)).toBe('Fecha inválida');
    expect(inputOf(fixture, 'fecha').getAttribute('aria-invalid')).toBe('true');
  });

  it('una fecha incompleta queda inválida al salir del campo', async () => {
    const fixture = await setup();

    await type(fixture, 'fecha', '05/03');

    expect(fixture.componentInstance.fecha.errors).toEqual({ fechaInvalida: true });
    expect(errorText(fixture)).toBe('Fecha inválida');
  });

  it('con hora convierte la hora de Lima a UTC', async () => {
    const fixture = await setup();

    await type(fixture, 'fecha-hora', '11/12/2026 09:00');

    expect(fixture.componentInstance.fechaHora.value).toBe('2026-12-11T14:00:00Z');
  });

  it('muestra en hora de Lima un valor UTC recibido de la API', async () => {
    const fixture = await setup();

    fixture.componentInstance.fechaHora.setValue('2026-12-11T14:00:00Z');
    await fixture.whenStable();

    expect(inputOf(fixture, 'fecha-hora').value).toBe('11/12/2026 09:00');
  });

  it('al elegir un día en el calendario muestra ese día en dd/MM/yyyy', async () => {
    const fixture = await setup();
    fixture.componentInstance.fecha.setValue('2027-03-10');
    await fixture.whenStable();

    const calendarButton = (fixture.nativeElement as HTMLElement).querySelector(
      'button[aria-label="Abrir calendario"]',
    ) as HTMLButtonElement;
    calendarButton.click();
    await fixture.whenStable();
    const dayButton = [...document.querySelectorAll<HTMLButtonElement>('hlm-calendar button')].find(
      (button) => button.textContent?.trim() === '5' && button.dataset['outside'] !== 'true',
    );
    dayButton?.click();
    await fixture.whenStable();

    expect(dayButton).toBeDefined();
    expect(inputOf(fixture, 'fecha').value).toBe('05/03/2027');
    expect(fixture.componentInstance.fecha.value).toBe('2027-03-05');
  });

  it('en inglés interpreta el mismo formato dd/MM/yyyy', async () => {
    const fixture = await setup();
    await TestBed.inject(LanguageService).setLanguage('en');

    await type(fixture, 'fecha', '05/03/2027');

    expect(fixture.componentInstance.fecha.value).toBe('2027-03-05');
  });

  it('en inglés el mensaje de error sale traducido', async () => {
    const fixture = await setup();
    await TestBed.inject(LanguageService).setLanguage('en');

    await type(fixture, 'fecha', '31/02/2027');

    expect(errorText(fixture)).toBe('Invalid date');
  });
});
