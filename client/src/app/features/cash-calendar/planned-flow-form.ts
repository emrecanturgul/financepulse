import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { CATEGORY_TYPE_LABELS, Category } from '../../core/api/categories-api.service';
import { PlannedCashFlowsApi, PlannedCurrency, Frequency } from '../../core/api/planned-cash-flows-api.service';
import { applyProblemDetails } from '../../core/api/problem-details';
import { toIsoDate } from '../../core/api/rates-api.service';
import { FieldError } from '../../shared/field-error/field-error';
import { maxTwoDecimals, notBeforeSibling } from '../../shared/validators';
import { CURRENCIES } from '../transactions/transactions.logic';
import { FREQUENCIES, FREQUENCY_LABELS, isRepeating, toCreateRequest } from './cash-calendar.logic';

@Component({
  selector: 'app-planned-flow-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldError],
  templateUrl: './planned-flow-form.html',
})
export class PlannedFlowForm {
  private readonly api = inject(PlannedCashFlowsApi);
  private readonly destroyRef = inject(DestroyRef);

  readonly categories = input.required<Category[]>();
  readonly created = output<void>();
  readonly cancelled = output<void>();

  protected readonly currencies = CURRENCIES;
  protected readonly frequencies = FREQUENCIES;
  protected readonly frequencyLabels = FREQUENCY_LABELS;
  protected readonly typeLabels = CATEGORY_TYPE_LABELS;
  protected readonly incomeCategories = computed(() => this.categories().filter((c) => c.type === 'Income'));
  protected readonly expenseCategories = computed(() => this.categories().filter((c) => c.type === 'Expense'));

  protected readonly form = inject(FormBuilder).nonNullable.group({
    categoryId: ['', Validators.required],
    description: ['', [Validators.required, Validators.maxLength(200)]],
    amount: [null as number | null, [Validators.required, Validators.min(0.01), maxTwoDecimals]],
    currency: ['TRY' as PlannedCurrency, Validators.required],
    frequency: ['Once' as Frequency, Validators.required],
    startDate: [toIsoDate(new Date()), Validators.required],
    endDate: [{ value: '', disabled: true }, notBeforeSibling('startDate', 'endBeforeStart')],
  });
  protected readonly repeating = toSignal(
    this.form.controls.frequency.valueChanges.pipe(),
    { initialValue: this.form.controls.frequency.value },
  );
  protected readonly showEndDate = computed(() => isRepeating(this.repeating()));
  protected readonly busy = signal(false);
  protected readonly message = signal<string | null>(null);

  constructor() {
    // A one-off item has no end date: disable (and clear) the control so it is neither validated nor sent.
    this.form.controls.frequency.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((frequency) => {
      const end = this.form.controls.endDate;
      if (isRepeating(frequency)) {
        end.enable();
      } else {
        end.reset('');
        end.disable();
      }
    });
    this.form.controls.startDate.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.form.controls.endDate.updateValueAndValidity());
  }

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    const request = toCreateRequest({ ...this.form.getRawValue(), amount: this.form.getRawValue().amount as number });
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
