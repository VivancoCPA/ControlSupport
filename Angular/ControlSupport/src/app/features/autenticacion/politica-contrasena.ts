import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { PasswordPolicy } from './autenticacion.api';

/**
 * Valida la contraseña con la política de la API para mostrar los errores traducidos junto al campo
 * (design D8). La API vuelve a validar: esto solo evita un viaje y da mensajes en el idioma activo.
 */
export function passwordPolicyValidator(policy: () => PasswordPolicy | null): ValidatorFn {
  return (control: AbstractControl<string>): ValidationErrors | null => {
    const value = control.value ?? '';
    const rules = policy();
    if (value === '' || rules === null) {
      return null;
    }
    const errors: ValidationErrors = {};
    if (value.length < rules.minLength) {
      errors['minLength'] = { min: rules.minLength };
    }
    if (value.length > rules.maxLength) {
      errors['maxLength'] = { max: rules.maxLength };
    }
    if (rules.requiresUppercase && !/[A-Z]/.test(value)) {
      errors['uppercase'] = true;
    }
    if (rules.requiresLowercase && !/[a-z]/.test(value)) {
      errors['lowercase'] = true;
    }
    if (rules.requiresDigit && !/\d/.test(value)) {
      errors['digit'] = true;
    }
    return Object.keys(errors).length > 0 ? errors : null;
  };
}

/** La confirmación debe ser igual a la nueva contraseña (se valida en el control de confirmación). */
export function matchesValidator(otherControl: () => AbstractControl<string> | null): ValidatorFn {
  return (control: AbstractControl<string>): ValidationErrors | null => {
    const other = otherControl();
    return other && control.value !== '' && control.value !== other.value
      ? { mismatch: true }
      : null;
  };
}
