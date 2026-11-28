import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CashPosition, CashPositionApi } from '../../core/api/cash-position-api.service';
import { applyProblemDetails } from '../../core/api/problem-details';
import { toIsoDate } from '../../core/api/rates-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { FieldError } from '../../shared/field-error/field-error';
import { maxTwoDecimals, nonNegative, notFutureDate } from '../../shared/validators';

@Component({
  selector: 'app-cash-settings-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './cash-settings-page.html',
})
export class CashSettingsPage implements OnInit {
  private readonly api = inject(CashPositionApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly today = toIsoDate(new Date());
  protected readonly form = inject(FormBuilder).nonNullable.group({
    // Negative opening balances are allowed (overdraft), so no min validator here.
    openingBalance: [null as number | null, [Validators.required, maxTwoDecimals]],
    openingBalanceDate: ['', [Validators.required, notFutureDate()]],
    minimumCashBuffer: [0 as number | null, [Validators.required, nonNegative, maxTwoDecimals]],
  });
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    this.api
      .get()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (position) => {
          this.show(position);
          this.state.set('ready');
        },
        error: () => this.state.set('error'),
      });
  }

  private show(position: CashPosition): void {
    this.form.reset({
      openingBalance: position.openingBalance,
      openingBalanceDate: position.openingBalanceDate ?? '',
      minimumCashBuffer: position.minimumCashBuffer,
    });
    // Viewers read only; the API rejects their PUT anyway.
    if (this.auth.isManager()) this.form.enable();
    else this.form.disable();
  }

  protected submit(): void {
    if (!this.auth.isManager()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    this.success.set(null);
    const value = this.form.getRawValue();
    this.api
      .update({
        openingBalance: value.openingBalance as number,
        openingBalanceDate: value.openingBalanceDate,
        minimumCashBuffer: value.minimumCashBuffer as number,
      })
      .subscribe({
        next: (position) => {
          this.busy.set(false);
          this.show(position);
          this.success.set('Nakit ayarları kaydedildi.');
        },
        error: (error: unknown) => {
          this.busy.set(false);
          this.message.set(applyProblemDetails(this.form, error));
        },
      });
  }
}
