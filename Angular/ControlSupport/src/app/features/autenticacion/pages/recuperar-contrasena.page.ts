import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { firstValueFrom } from 'rxjs';
import { ToastService } from '../../../core/avisos/toast.service';
import { AutenticacionApi } from '../autenticacion.api';
import { AuthLayoutComponent } from '../components/auth-layout.component';

/**
 * "Olvidé mi contraseña" (HU-SEG-02). El mensaje es siempre el mismo, exista o no el correo, para no
 * revelar qué cuentas existen.
 */
@Component({
  selector: 'app-recuperar-contrasena-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    TranslocoPipe,
    HlmButton,
    HlmInput,
    HlmFieldImports,
    AuthLayoutComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-auth-layout>
      <h1 class="text-xl font-medium text-foreground">{{ 'auth.forgot.title' | transloco }}</h1>
      @if (sent()) {
        <p class="mt-4 text-body" role="status">{{ 'auth.forgot.sent' | transloco }}</p>
      } @else {
        <p class="mt-1 text-muted-foreground">{{ 'auth.forgot.description' | transloco }}</p>
        <form class="mt-6 flex flex-col gap-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <div hlmField>
            <label hlmFieldLabel for="forgot-email">{{ 'auth.login.email' | transloco }}</label>
            <input
              hlmInput
              id="forgot-email"
              type="email"
              autocomplete="username"
              formControlName="email"
            />
            <hlm-field-error validator="required">{{
              'auth.validation.emailRequired' | transloco
            }}</hlm-field-error>
            <hlm-field-error validator="email">{{
              'auth.validation.emailInvalid' | transloco
            }}</hlm-field-error>
          </div>
          <button hlmBtn type="submit" class="w-full" [disabled]="submitting()">
            {{ 'auth.forgot.submit' | transloco }}
          </button>
        </form>
      }
      <a routerLink="/login" class="mt-4 block text-center text-sm text-link hover:underline">
        {{ 'auth.forgot.backToLogin' | transloco }}
      </a>
    </app-auth-layout>
  `,
})
export class RecuperarContrasenaPage {
  private readonly api = inject(AutenticacionApi);
  private readonly toastService = inject(ToastService);

  protected readonly submitting = signal(false);
  protected readonly sent = signal(false);
  protected readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
  });

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    try {
      await firstValueFrom(this.api.requestReset(this.form.controls.email.value.trim()));
      this.sent.set(true);
      this.toastService.success('auth.forgot.sent');
    } catch {
      // El interceptor de errores ya mostró el aviso (por ejemplo, demasiados pedidos).
    } finally {
      this.submitting.set(false);
    }
  }
}
