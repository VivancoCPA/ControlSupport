import { TestBed } from '@angular/core/testing';
import { AppConfig, AppConfigService } from './app-config.service';

const validConfig: AppConfig = {
  apiBaseUrl: 'https://inventario.example/api/',
  apiVersion: 'v1',
  defaultLanguage: 'es',
  supportedLanguages: ['es', 'en'],
  dateFormat: 'dd/MM/yyyy',
  timeZone: 'America/Lima',
  toastDurationMs: 4000,
  maxUploadSizeMb: 10,
};

function mockConfigResponse(body: unknown, status = 200): void {
  vi.stubGlobal(
    'fetch',
    vi.fn().mockResolvedValue({
      ok: status >= 200 && status < 300,
      status,
      json: () => Promise.resolve(body),
    }),
  );
}

describe('AppConfigService', () => {
  let service: AppConfigService;

  beforeEach(() => {
    service = TestBed.inject(AppConfigService);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('carga config.json y expone sus valores', async () => {
    mockConfigResponse(validConfig);

    await service.load();

    expect(service.value).toEqual(validConfig);
    expect(service.config()?.apiBaseUrl).toBe('https://inventario.example/api/');
  });

  it('descarga config/config.json relativo a la base del documento y sin caché', async () => {
    mockConfigResponse(validConfig);

    await service.load();

    const [url, options] = vi.mocked(fetch).mock.calls[0];
    expect(String(url)).toBe(new URL('config/config.json', document.baseURI).toString());
    expect(options).toEqual({ cache: 'no-store' });
  });

  it('rechaza y nombra la clave cuando falta una obligatoria', async () => {
    const withoutApiBaseUrl: Partial<AppConfig> = { ...validConfig };
    delete withoutApiBaseUrl.apiBaseUrl;
    mockConfigResponse(withoutApiBaseUrl);

    await expect(service.load()).rejects.toThrow('apiBaseUrl');
    expect(service.config()).toBeNull();
  });

  it('rechaza un idioma no soportado y nombra la clave', async () => {
    mockConfigResponse({ ...validConfig, defaultLanguage: 'fr' });

    await expect(service.load()).rejects.toThrow('defaultLanguage');
  });

  it('rechaza cuando la descarga falla', async () => {
    mockConfigResponse({}, 404);

    await expect(service.load()).rejects.toThrow('HTTP 404');
  });

  it('falla si se lee la configuración antes de cargarla', () => {
    expect(() => service.value).toThrow('antes de cargarla');
  });
});
