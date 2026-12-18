import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subscription, catchError, of } from 'rxjs';
import { BudgetUsage, BudgetUsageItem, BudgetsApi } from '../../core/api/budgets-api.service';
import { CategoriesApi, Category } from '../../core/api/categories-api.service';
import { applyProblemDetails, problemMessage } from '../../core/api/problem-details';
import { AuthService } from '../../core/auth/auth.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { FieldError } from '../../shared/field-error/field-error';
import { maxTwoDecimals } from '../../shared/validators';
import { WidgetState } from '../../shared/widget-state';
import { formatMoney } from '../transactions/transactions.logic';
import {
  BUDGET_STATE_LABELS,
  barPercent,
  budgetState,
  currentMonth,
  formatPercent,
  isMonth,
  monthLabel,
  shiftMonth,
} from './budget.logic';

@Component({
  selector: 'app-budget-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, FieldError],
  templateUrl: './budget-page.html',
  styleUrl: './budget-page.scss',
})
export class BudgetPage implements OnInit {
  private readonly api = inject(BudgetsApi);
  private readonly categoriesApi = inject(CategoriesApi);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);
  private usageRequest: Subscription | null = null;
  protected readonly auth = inject(AuthService);

  protected readonly stateLabels = BUDGET_STATE_LABELS;
  protected readonly budgetState = budgetState;
  protected readonly barPercent = barPercent;
  protected readonly formatPercent = formatPercent;
  protected readonly monthLabel = monthLabel;
  protected readonly formatTry = (value: number): string => formatMoney(value, 'TRY');

  protected readonly month = signal(currentMonth());
  protected readonly usage = signal<BudgetUsage | null>(null);
  protected readonly state = signal<WidgetState>('loading');
  protected readonly categories = signal<Category[]>([]);
  protected readonly categoriesLoaded = signal(false);
  protected readonly expenseCategories = computed(() => this.categories().filter((c) => c.type === 'Expense'));
  protected readonly totalState = computed(() => {
    const usage = this.usage();
    return usage && usage.totalBudget > 0 ? budgetState(usage.totalSpent / usage.totalBudget) : 'normal';
  });

  protected readonly form = inject(FormBuilder).nonNullable.group({
    categoryId: ['', Validators.required],
    amount: [null as number | null, [Validators.required, Validators.min(0.01), maxTwoDecimals]],
  });
  protected readonly editing = signal(false);
  protected readonly busy = signal(false);
  protected readonly formMessage = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly deleteError = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);

  ngOnInit(): void {
    this.categoriesApi
      .list()
      .pipe(
        catchError(() => of<Category[]>([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((list) => {
        this.categories.set(list);
        this.categoriesLoaded.set(true);
      });
    this.load();
    // Only an alert for the month on screen changes what is shown.
    this.realtime.budgetThresholdCrossed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((message) => {
      if (message.month === this.month()) this.load(true);
    });
    this.realtime.reconnected$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.load(true));
  }

  /** Silent loads keep the current numbers on screen until the new ones arrive. */
  protected load(silent = false): void {
    this.usageRequest?.unsubscribe();
    if (!silent || this.state() !== 'ready') this.state.set('loading');
    this.usageRequest = this.api
      .usage(this.month())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (usage) => {
          this.usage.set(usage);
          this.state.set(usage.items.length === 0 ? 'empty' : 'ready');
        },
        error: () => {
          if (!silent || this.state() !== 'ready') this.state.set('error');
        },
      });
  }

  protected setMonth(month: string): void {
    // A cleared native month input yields '' - keep the current month instead of calling the API with it.
    if (!isMonth(month) || month === this.month()) return;
    this.month.set(month);
    this.resetMessages();
    this.load();
  }

  protected onMonthInput(event: Event): void {
    this.setMonth((event.target as HTMLInputElement).value);
  }

  protected shift(delta: number): void {
    this.setMonth(shiftMonth(this.month(), delta));
  }

  private resetMessages(): void {
    this.notice.set(null);
    this.deleteError.set(null);
    this.confirmingId.set(null);
  }

  /** Fills the form with an existing budget; saving it again is an upsert. */
  protected edit(item: BudgetUsageItem): void {
    this.resetMessages();
    this.editing.set(true);
    this.form.reset({ categoryId: item.categoryId, amount: item.budget });
    this.form.controls.categoryId.disable();
  }

  protected cancelEdit(): void {
    this.editing.set(false);
    this.form.controls.categoryId.enable();
    this.form.reset({ categoryId: '', amount: null });
    this.formMessage.set(null);
  }

  protected submit(): void {
    if (!this.auth.isManager()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.busy.set(true);
    this.formMessage.set(null);
    this.notice.set(null);
    const value = this.form.getRawValue();
    this.api
      .set({ categoryId: value.categoryId, month: this.month(), amount: value.amount as number })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.cancelEdit();
          this.notice.set('Bütçe kaydedildi.');
          this.load();
        },
        error: (error: unknown) => {
          this.busy.set(false);
          this.formMessage.set(applyProblemDetails(this.form, error));
        },
      });
  }

  protected askDelete(id: string): void {
    this.resetMessages();
    this.confirmingId.set(id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(item: BudgetUsageItem): void {
    this.deletingId.set(item.budgetId);
    this.deleteError.set(null);
    this.api.delete(item.budgetId).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.notice.set('Bütçe silindi.');
        this.load();
      },
      error: (error: unknown) => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.deleteError.set(problemMessage(error, 'Bütçe silinemedi.'));
      },
    });
  }
}
