import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { AbstractControl } from '@angular/forms';

@Component({
  selector: 'app-field-error',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (message(); as text) {
      <p class="field-error" [id]="id()" role="alert">{{ text }}</p>
    }
  `,
})
export class FieldError {
  readonly control = input.required<AbstractControl>();
  readonly id = input<string>();

  // Not a signal-based read of control state, so the template re-evaluates on each change detection.
  message(): string | null {
    const control = this.control();
    if (!control.touched || !control.errors) return null;
    const errors = control.errors;
    if (errors['server']) return errors['server'] as string;
    if (errors['required']) return 'Bu alan zorunludur.';
    if (errors['email']) return 'Geçerli bir e-posta adresi girin.';
    if (errors['minlength']) return 'Değer çok kısa.';
    return 'Geçersiz değer.';
  }
}
