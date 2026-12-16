import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { ToastService } from '../../../core/avisos/toast.service';
import { safeReturnUrl } from '../../../core/auth/auth.guards';
import { AuthStore } from '../../../core/auth/auth.store';
import { getFieldErrors, readApiProblem } from '../../../core/errores/problem-details';
import { PreferenciasUsuarioService } from '../../../core/preferencias/preferencias-usuario.service';
import { AuthLayoutComponent } from '../components/auth-layout.component';

/**
 * Inicio de sesión (HU-SEG-01). Con varias empresas o sedes lleva a elegir el contexto; si no, a la ruta
 * pedida antes del login. Cualquier rechazo muestra el mismo mensaje (no revela si la cuenta existe).
 */
@Component({
  selector: 'app-login-page',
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
      <h1 class="text-xl font-medium text-foreground">{{ 'auth.login.title' | transloco }}</h1>
      <form class="mt-6 flex flex-col gap-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <div hlmField>
          <label hlmFieldLabel for="login-email">{{ 'auth.login.email' | transloco }}</label>
          <input
            hlmInput
            id="login-email"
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
        <div hlmField>
          <label hlmFieldLabel for="login-password">{{ 'auth.login.password' | transloco }}</label>
          <input
            hlmInput
            id="login-password"
            type="password"
            autocomplete="current-password"
            formControlName="password"
          />
          <hlm-field-error validator="required">{{
            'auth.validation.passwordRequired' | transloco
          }}</hlm-field-error>
        </div>
        <button hlmBtn type="submit" class="w-full" [disabled]="submitting()">
          {{ 'auth.login.submit' | transloco }}
        </button>
        <a routerLink="/recuperar-contrasena" class="self-center text-sm text-link hover:underline">
          {{ 'auth.login.forgotPassword' | transloco }}
        </a>
      </form>
    </app-auth-layout>
  `,
})
export class LoginPage {
  private readonly authStore = inject(AuthStore);
  private readonly preferencias = inject(PreferenciasUsuarioService);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly returnUrl = inject(ActivatedRoute).snapshot.queryParamMap.get('returnUrl');

  protected readonly submitting = signal(false);
  protected readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    try {
      const { email, password } = this.form.getRawValue();
      const session = await this.authStore.login(email.trim(), password);
      await this.preferencias.applyProfile(session.preferencias);
      if (session.requiereSeleccionContexto) {
        await this.router.navigate(['/contexto'], {
          queryParams: this.returnUrl ? { returnUrl: this.returnUrl } : {},
        });
      } else {
        await this.router.navigateByUrl(safeReturnUrl(this.returnUrl));
      }
    } catch (error) {
      this.showError(error);
    } finally {
      this.submitting.set(false);
    }
  }

  private showError(error: unknown): void {
    if (!(error instanceof HttpErrorResponse)) {
      return;
    }
    if (error.status === 401) {
      // El interceptor de errores no avisa los 401: este es el rechazo del login.
      this.toastService.error(`errors.${readApiProblem(error)?.code ?? 'CREDENCIALES_INVALIDAS'}`);
      this.form.controls.password.reset();
      return;
    }
    // La API valida lo mismo que el formulario: sus errores se muestran con los mensajes traducidos.
    const fieldErrors = getFieldErrors(error);
    if (fieldErrors['email']) {
      this.form.controls.email.setErrors({ email: true });
    }
    if (fieldErrors['contrasena']) {
      this.form.controls.password.setErrors({ required: true });
    }
  }
}
