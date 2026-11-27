import { ChangeDetectionStrategy, Component, inject, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CreateFxPositionRequest, FxPositionKind, FxPositionsApi } from '../../core/api/fx-positions-api.service';
import { applyProblemDetails } from '../../core/api/problem-details';
import { FxCurrency } from '../../core/api/rates-api.service';
import { FieldError } from '../../shared/field-error/field-error';
import { maxTwoDecimals } from '../../shared/validators';
import { FX_CURRENCIES, KIND_LABELS } from './fx-position.logic';

@Component({
  selector: 'app-fx-position-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './fx-position-form.html',
  // Same panel look as the transaction form.
  styleUrl: '../transactions/transaction-form.scss',
})
export class FxPositionForm {
  private readonly api = inject(FxPositionsApi);

  readonly created = output<void>();
  readonly cancelled = output<void>();

  protected readonly currencies = FX_CURRENCIES;
  protected readonly kindLabels = KIND_LABELS;

  protected readonly form = inject(FormBuilder).nonNullable.group({
    kind: ['Liability' as FxPositionKind, Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01), maxTwoDecimals]],
    currency: ['USD' as FxCurrency, Validators.required],
    counterparty: [''],
    dueDate: [''],
  });
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    const value = this.form.getRawValue();
    const request: CreateFxPositionRequest = {
      kind: value.kind,
      amount: value.amount as number,
      currency: value.currency,
      counterparty: value.counterparty.trim() || undefined,
      dueDate: value.dueDate || undefined,
    };
    this.api.create(request).subscribe({
      next: () => {
        this.busy.set(false);
        this.created.emit();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        this.message.set(applyProblemDetails(this.form, error));
      },
    });
  }
}
