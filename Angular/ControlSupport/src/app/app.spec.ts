import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { provideTestAppConfig } from './core/config/app-config.testing';
import { provideTestTransloco } from './core/idioma/transloco.testing';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideTestAppConfig(), provideTestTransloco({ es: {} })],
    }).compileComponents();
  });

  it('monta el router-outlet y el contenedor de avisos', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;

    expect(element.querySelector('router-outlet')).not.toBeNull();
    expect(element.querySelector('hlm-toaster')).not.toBeNull();
  });
});
