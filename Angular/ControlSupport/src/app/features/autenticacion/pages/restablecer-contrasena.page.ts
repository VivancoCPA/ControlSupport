import { Location } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoPipe } from '@jsverse/transloco';
import { HlmButton } from '@spartan-ng/helm/button';
import { HlmFieldImports } from '@spartan-ng/helm/field';
import { HlmInput } from '@spartan-ng/helm/input';
import { firstValueFrom } from 'rxjs';
import { ToastService } from '../../../core/avisos/toast.service';
import { getFieldErrors, readApiProblem } from '../../../core/errores/problem-details';
import { AutenticacionApi, PasswordPolicy, toPasswordPolicy } from '../autenticacion.api';
import { AuthLayoutComponent } from '../components/auth-layout.component';
import { matchesValidator, passwordPolicyValidator } from '../politica-contrasena';

export const RESET_ROUTE = '/restablecer-contrasena';
const INVALID_TOKEN_CODE = 'TOKEN_RECUPERACION_INVALIDO';

/**
 * Restablecer la contraseña con el enlace del correo (HU-SEG-02). El token se quita de la barra de
 * direcciones apenas se lee, para que no quede en el historial ni se comparta por error.
 */
@Component({
  selector: 'app-restablecer-contrasena-page',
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
      <h1 class="text-xl font-medium text-foreground">{{ 'auth.reset.title' | transloco }}</h1>
      @if (invalidLink()) {
        <p class="mt-4 text-body" role="alert">{{ 'auth.reset.invalidLink' | transloco }}</p>
        <a
          routerLink="/recuperar-contrasena"
          class="mt-4 block text-center text-sm text-link hover:underline"
        >
          {{ 'auth.reset.requestNew' | transloco }}
        </a>
      } @else {
        <form class="mt-6 flex flex-col gap-4" [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <div hlmField>
            <label hlmFieldLabel for="reset-password">{{
              'auth.reset.newPassword' | transloco
            }}</label>
            <input
              hlmInput
              id="reset-password"
              type="password"
              autocomplete="new-password"
              formControlName="newPassword"
            />
            <hlm-field-error validator="required">{{
              'auth.validation.passwordRequired' | transloco
            }}</hlm-field-error>
            <hlm-field-error validator="minLength">{{
              'auth.validation.minLength' | transloco: { min: policy()?.minLength }
            }}</hlm-field-error>
            <hlm-field-error validator="maxLength">{{
              'auth.validation.maxLength' | transloco: { max: policy()?.maxLength }
            }}</hlm-field-error>
            <hlm-field-error validator="uppercase">{{
              'auth.validation.uppercase' | transloco
            }}</hlm-field-error>
            <hlm-field-error validator="lowercase">{{
              'auth.validation.lowercase' | transloco
            }}</hlm-field-error>
            <hlm-field-error validator="digit">{{
              'auth.validation.digit' | transloco
            }}</hlm-field-error>
            <hlm-field-error validator="notAllowed">{{
              'auth.validation.notAllowed' | transloco
            }}</hlm-field-error>
          </div>
          <div hlmField>
            <label hlmFieldLabel for="reset-confirm">{{
              'auth.reset.confirmPassword' | transloco
            }}</label>
            <input
              hlmInput
              id="reset-confirm"
              type="password"
              autocomplete="new-password"
              formControlName="confirmPassword"
            />
            <hlm-field-error validator="required">{{
              'auth.validation.passwordRequired' | transloco
            }}</hlm-field-error>
            <hlm-field-error validator="mismatch">{{
              'auth.validation.mismatch' | transloco
            }}</hlm-field-error>
          </div>
          <button hlmBtn type="submit" class="w-full" [disabled]="submitting()">
            {{ 'auth.reset.submit' | transloco }}
          </button>
        </form>
      }
    </app-auth-layout>
  `,
})
export class RestablecerContrasenaPage {
  private readonly api = inject(AutenticacionApi);
  private readonly toastService = inject(ToastService);
  private readonly router = inject(Router);
  private readonly token = inject(ActivatedRoute).snapshot.queryParamMap.get('token');

  protected readonly policy = signal<PasswordPolicy | null>(null);
  protected readonly invalidLink = signal(this.token === null);
  protected readonly submitting = signal(false);
  private readonly newPassword = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, passwordPolicyValidator(() => this.policy())],
  });
  protected readonly form = new FormGroup({
    newPassword: this.newPassword,
    confirmPassword: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, matchesValidator(() => this.newPassword)],
    }),
  });

  constructor() {
    if (this.token !== null) {
      inject(Location).replaceState(RESET_ROUTE);
    }
    this.form.controls.newPassword.valueChanges.subscribe(() =>
      this.form.controls.confirmPassword.updateValueAndValidity({ emitEvent: false }),
    );
    void this.loadPolicy();
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid || this.token === null) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    try {
      await firstValueFrom(
        this.api.resetPassword(this.token, this.form.controls.newPassword.value),
      );
      this.toastService.success('auth.reset.success');
      await this.router.navigateByUrl('/login');
    } catch (error) {
      this.showError(error);
    } finally {
      this.submitting.set(false);
    }
  }

  private async loadPolicy(): Promise<void> {
    try {
      this.policy.set(toPasswordPolicy(await firstValueFrom(this.api.getPasswordPolicy())));
      this.form.controls.newPassword.updateValueAndValidity();
    } catch {
      // Sin la política, la API valida al enviar y sus errores se muestran junto al campo.
    }
  }

  private showError(error: unknown): void {
    if (!(error instanceof HttpErrorResponse)) {
      return;
    }
    if (readApiProblem(error)?.code === INVALID_TOKEN_CODE) {
      // El aviso lo muestra el interceptor de errores; la pantalla ofrece pedir un enlace nuevo.
      this.invalidLink.set(true);
      return;
    }
    if (getFieldErrors(error)['nuevaContrasena']) {
      this.form.controls.newPassword.setErrors({ notAllowed: true });
      this.form.controls.newPassword.markAsTouched();
    }
  }
}
