import { TestBed } from '@angular/core/testing';
import { THEME_STORAGE_KEY, ThemeService } from './tema.service';

/** matchMedia simulado: permite fijar el modo del sistema operativo y emitir cambios. */
function mockSystemColorScheme(initiallyDark: boolean) {
  const listeners: ((event: MediaQueryListEvent) => void)[] = [];
  const mediaQuery = {
    matches: initiallyDark,
    addEventListener: (_type: string, listener: (event: MediaQueryListEvent) => void) =>
      listeners.push(listener),
    removeEventListener: vi.fn(),
  };
  vi.stubGlobal('matchMedia', vi.fn().mockReturnValue(mediaQuery));
  return {
    changeTo(dark: boolean) {
      mediaQuery.matches = dark;
      listeners.forEach((listener) => listener({ matches: dark } as MediaQueryListEvent));
    },
  };
}

function createService(): ThemeService {
  const service = TestBed.inject(ThemeService);
  TestBed.tick();
  return service;
}

const html = () => document.documentElement;

describe('ThemeService', () => {
  beforeEach(() => {
    localStorage.clear();
    html().classList.remove('dark');
  });

  afterEach(() => vi.unstubAllGlobals());

  it('sin preferencia guardada usa Sistema y sigue el modo del sistema operativo', () => {
    mockSystemColorScheme(true);

    const service = createService();

    expect(service.preference()).toBe('system');
    expect(service.resolvedTheme()).toBe('dark');
    expect(html().classList.contains('dark')).toBe(true);
    expect(html().style.colorScheme).toBe('dark');
  });

  it('con Oscuro guardado y el sistema en claro aplica el tema oscuro', () => {
    mockSystemColorScheme(false);
    localStorage.setItem(THEME_STORAGE_KEY, 'dark');

    const service = createService();

    expect(service.resolvedTheme()).toBe('dark');
    expect(html().classList.contains('dark')).toBe(true);
  });

  it('trata un valor guardado inválido como Sistema', () => {
    mockSystemColorScheme(false);
    localStorage.setItem(THEME_STORAGE_KEY, 'azul');

    const service = createService();

    expect(service.preference()).toBe('system');
    expect(service.resolvedTheme()).toBe('light');
    expect(html().classList.contains('dark')).toBe(false);
  });

  it('con Sistema, un cambio del sistema operativo cambia el tema en vivo', () => {
    const system = mockSystemColorScheme(false);
    const service = createService();

    system.changeTo(true);
    TestBed.tick();

    expect(service.resolvedTheme()).toBe('dark');
    expect(html().classList.contains('dark')).toBe(true);
  });

  it('con Claro fijado, un cambio del sistema operativo no cambia el tema', () => {
    const system = mockSystemColorScheme(false);
    localStorage.setItem(THEME_STORAGE_KEY, 'light');
    const service = createService();

    system.changeTo(true);
    TestBed.tick();

    expect(service.resolvedTheme()).toBe('light');
    expect(html().classList.contains('dark')).toBe(false);
  });

  it('setPreference guarda la elección en localStorage y la aplica', () => {
    mockSystemColorScheme(false);
    const service = createService();

    service.setPreference('dark');
    TestBed.tick();

    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
    expect(html().classList.contains('dark')).toBe(true);
  });
});
