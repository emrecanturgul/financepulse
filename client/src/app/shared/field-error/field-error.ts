import { ChangeDetectionStrategy, Component, computed, effect, input, signal } from '@angular/core';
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

  // Control state is not a signal: bump a counter on every control event so this OnPush view refreshes.
  private readonly version = signal(0);

  constructor() {
    effect((onCleanup) => {
      const subscription = this.control().events.subscribe(() => this.version.update((v) => v + 1));
      onCleanup(() => subscription.unsubscribe());
    });
  }

  protected readonly message = computed<string | null>(() => {
    this.version();
    const control = this.control();
    if (!control.touched || !control.errors) return null;
    const errors = control.errors;
    if (errors['server']) return errors['server'] as string;
    if (errors['required']) return 'Bu alan zorunludur.';
    if (errors['email']) return 'Geçerli bir e-posta adresi girin.';
    if (errors['minlength']) return 'Değer çok kısa.';
    if (errors['maxlength']) return 'Değer çok uzun.';
    if (errors['min']) return 'Tutar sıfırdan büyük olmalıdır.';
    if (errors['decimals']) return 'Tutar en fazla 2 ondalık basamak içerebilir.';
    if (errors['futureDate']) return 'Tarih bugünden sonra olamaz.';
    if (errors['negative']) return 'Değer sıfırdan küçük olamaz.';
    if (errors['endBeforeStart']) return 'Bitiş tarihi başlangıç tarihinden önce olamaz.';
    if (errors['dueBeforeIssue']) return 'Vade tarihi fatura tarihinden önce olamaz.';
    if (errors['paidBeforeIssue']) return 'Ödeme tarihi fatura tarihinden önce olamaz.';
    if (errors['taxNumber']) return 'Vergi numarası 10 (VKN) ya da 11 (TCKN) haneli olmalıdır.';
    return 'Geçersiz değer.';
  });
}
