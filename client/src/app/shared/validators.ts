import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { toIsoDate } from '../core/api/rates-api.service';

/** Money has at most 2 decimals; compares in cents so 0.07 * 100 float noise does not matter. */
export const maxTwoDecimals: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value;
  if (typeof value !== 'number' || Number.isNaN(value)) return null;
  return Math.abs(value * 100 - Math.round(value * 100)) < 1e-6 ? null : { decimals: true };
};

/** ISO date text compares lexicographically, so no Date parsing (and no time zone shift) is needed. */
export function notFutureDate(today: () => string = () => toIsoDate(new Date())): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = control.value as string | null;
    return value && value > today() ? { futureDate: true } : null;
  };
}

/** Empty is allowed ("not given"); otherwise 10 digits (VKN) or 11 digits (TCKN). */
export const taxNumber: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = ((control.value as string | null) ?? '').trim();
  return value === '' || /^(\d{10}|\d{11})$/.test(value) ? null : { taxNumber: true };
};

/** Zero is fine (a buffer of 0), negatives are not. */
export const nonNegative: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value;
  return typeof value === 'number' && value < 0 ? { negative: true } : null;
};

/** This date must not precede a sibling date control; empty values are left to `required`. */
export function notBeforeSibling(siblingName: string, errorKey: string): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = control.value as string | null;
    const other = control.parent?.get(siblingName)?.value as string | null | undefined;
    return value && other && value < other ? { [errorKey]: true } : null;
  };
}
