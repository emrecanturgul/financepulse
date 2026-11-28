import { ChangeDetectionStrategy, Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Counterparty } from '../../core/api/counterparties-api.service';
import { InvoicesApi } from '../../core/api/invoices-api.service';
import { PlannedCurrency } from '../../core/api/planned-cash-flows-api.service';
import { applyProblemDetails } from '../../core/api/problem-details';
import { toIsoDate } from '../../core/api/rates-api.service';
import { FieldError } from '../../shared/field-error/field-error';
import { maxTwoDecimals, notBeforeSibling } from '../../shared/validators';
import { CURRENCIES } from '../transactions/transactions.logic';
import { KIND_LABELS } from './counterparties.logic';

@Component({
  selector: 'app-invoice-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './invoice-form.html',
})
export class InvoiceForm {
  private readonly api = inject(InvoicesApi);
  private readonly destroyRef = inject(DestroyRef);

  readonly counterparties = input.required<Counterparty[]>();
  readonly created = output<void>();
  readonly cancelled = output<void>();

  protected readonly currencies = CURRENCIES;
  protected readonly kindLabels = KIND_LABELS;

  protected readonly form = inject(FormBuilder).nonNullable.group({
    counterpartyId: ['', Validators.required],
    number: ['', [Validators.required, Validators.maxLength(50)]],
    amount: [null as number | null, [Validators.required, Validators.min(0.01), maxTwoDecimals]],
    currency: ['TRY' as PlannedCurrency, Validators.required],
    issueDate: [toIsoDate(new Date()), Validators.required],
    dueDate: ['', [Validators.required, notBeforeSibling('issueDate', 'dueBeforeIssue')]],
  });
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);

  constructor() {
    this.form.controls.issueDate.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.form.controls.dueDate.updateValueAndValidity());
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    const value = this.form.getRawValue();
    this.api
      .create({
        counterpartyId: value.counterpartyId,
        number: value.number.trim(),
        amount: value.amount as number,
        currency: value.currency,
        issueDate: value.issueDate,
        dueDate: value.dueDate,
      })
      .subscribe({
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
