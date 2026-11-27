import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { applyProblemDetails } from '../../core/api/problem-details';
import { toIsoDate } from '../../core/api/rates-api.service';
import { Category, CATEGORY_TYPE_LABELS } from '../../core/api/categories-api.service';
import { CreateTransactionRequest, TransactionsApi } from '../../core/api/transactions-api.service';
import { FieldError } from '../../shared/field-error/field-error';
import { maxTwoDecimals, notFutureDate } from '../../shared/validators';
import { CURRENCIES } from './transactions.logic';

@Component({
  selector: 'app-transaction-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './transaction-form.html',
  styleUrl: './transaction-form.scss',
})
export class TransactionForm {
  private readonly api = inject(TransactionsApi);

  readonly categories = input.required<Category[]>();
  readonly created = output<void>();
  readonly cancelled = output<void>();

  protected readonly today = toIsoDate(new Date());
  protected readonly currencies = CURRENCIES;
  protected readonly typeLabels = CATEGORY_TYPE_LABELS;
  protected readonly incomeCategories = computed(() => this.categories().filter((c) => c.type === 'Income'));
  protected readonly expenseCategories = computed(() => this.categories().filter((c) => c.type === 'Expense'));

  protected readonly form = inject(FormBuilder).nonNullable.group({
    categoryId: ['', Validators.required],
    date: [toIsoDate(new Date()), [Validators.required, notFutureDate()]],
    amount: [null as number | null, [Validators.required, Validators.min(0.01), maxTwoDecimals]],
    currency: ['TRY' as (typeof CURRENCIES)[number], Validators.required],
    description: [''],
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
    const request: CreateTransactionRequest = {
      categoryId: value.categoryId,
      date: value.date,
      amount: value.amount as number,
      currency: value.currency,
      description: value.description.trim() || undefined,
    };
    this.api.create(request).subscribe({
      next: () => {
        this.busy.set(false);
        this.created.emit();
      },
      error: (error: unknown) => {
        this.busy.set(false);
        // A 409 "no rate for this date" arrives here as the page-level message with the server's Turkish text.
        this.message.set(applyProblemDetails(this.form, error));
      },
    });
  }
}
