import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { BehaviorSubject, EMPTY, catchError, combineLatest, debounceTime, map, of, switchMap, tap } from 'rxjs';
import { CATEGORY_TYPE_LABELS, CategoriesApi, Category } from '../../core/api/categories-api.service';
import { problemMessage } from '../../core/api/problem-details';
import { Transaction, TransactionPage, TransactionsApi } from '../../core/api/transactions-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { formatRate } from '../rates/rates.logic';
import { TransactionForm } from './transaction-form';
import {
  CURRENCIES,
  EMPTY_FILTERS,
  PAGE_SIZES,
  TransactionFilters,
  filtersFromParams,
  filtersToParams,
  filtersToQuery,
  formatCount,
  formatMoney,
  formatShortDate,
  hasActiveFilters,
  nextSort,
  pageRange,
  sortDirection,
  totalPages,
  withChange,
} from './transactions.logic';

type ListState = 'loading' | 'ready' | 'empty' | 'error';

const LIST_ERROR = 'İşlemler şu anda alınamadı.';

@Component({
  selector: 'app-transactions-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, RouterLink, TransactionForm],
  templateUrl: './transactions-page.html',
  styleUrl: './transactions-page.scss',
})
export class TransactionsPage implements OnInit {
  private readonly api = inject(TransactionsApi);
  private readonly categoriesApi = inject(CategoriesApi);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly pageSizes = PAGE_SIZES;
  protected readonly currencies = CURRENCIES;
  protected readonly typeLabels = CATEGORY_TYPE_LABELS;
  protected readonly formatMoney = formatMoney;
  protected readonly formatShortDate = formatShortDate;
  protected readonly formatCount = formatCount;
  protected readonly formatRate = formatRate;
  protected readonly sortDirection = sortDirection;

  protected readonly filters = signal<TransactionFilters>(EMPTY_FILTERS);
  protected readonly state = signal<ListState>('loading');
  protected readonly errorText = signal(LIST_ERROR);
  protected readonly result = signal<TransactionPage | null>(null);
  protected readonly categories = signal<Category[]>([]);
  protected readonly categoriesLoaded = signal(false);

  protected readonly showForm = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly confirmingId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly deleteError = signal<string | null>(null);
  protected readonly rangeInvalid = signal(false);

  protected readonly pages = computed(() => totalPages(this.result()?.totalCount ?? 0, this.filters().pageSize));
  protected readonly range = computed(() =>
    pageRange(this.filters().page, this.filters().pageSize, this.result()?.items.length ?? 0),
  );
  protected readonly filtered = computed(() => hasActiveFilters(this.filters()));
  protected readonly incomeCategories = computed(() => this.categories().filter((c) => c.type === 'Income'));
  protected readonly expenseCategories = computed(() => this.categories().filter((c) => c.type === 'Expense'));

  protected readonly filterForm = inject(FormBuilder).nonNullable.group({
    from: '',
    to: '',
    categoryId: '',
    type: '',
    currency: '',
    search: '',
  });

  private readonly reload$ = new BehaviorSubject<void>(undefined);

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

    // The URL is the single source of truth: every change goes through navigation and comes back here.
    combineLatest([
      this.route.queryParamMap.pipe(map((params) => filtersFromParams((key) => params.get(key)))),
      this.reload$,
    ])
      .pipe(
        tap(([filters]) => {
          this.filters.set(filters);
          this.syncForm(filters);
          this.state.set('loading');
        }),
        switchMap(([filters]) =>
          this.api.list(filtersToQuery(filters)).pipe(
            map((page) => ({ filters, page })),
            catchError((error: unknown) => {
              this.state.set('error');
              // A 400 carries a Turkish explanation of the bad value; anything else stays generic.
              this.errorText.set(
                error instanceof HttpErrorResponse && error.status === 400 ? problemMessage(error, LIST_ERROR) : LIST_ERROR,
              );
              return EMPTY;
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(({ filters, page }) => {
        if (page.items.length === 0 && page.totalCount > 0 && filters.page > 1) {
          // Stale page number (rows were deleted): jump to the last page that exists.
          this.navigate({ ...filters, page: totalPages(page.totalCount, filters.pageSize) }, true);
          return;
        }
        this.result.set(page);
        this.state.set(page.items.length === 0 ? 'empty' : 'ready');
      });

    this.filterForm.valueChanges
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.applyForm());
  }

  private syncForm(filters: TransactionFilters): void {
    const current = this.filterForm.getRawValue();
    const next = {
      from: filters.from,
      to: filters.to,
      categoryId: filters.categoryId,
      type: filters.type as string,
      currency: filters.currency as string,
      search: filters.search,
    };
    // Compare with a trimmed search so the URL's trimmed value does not overwrite what the user is typing.
    if (JSON.stringify({ ...current, search: current.search.trim() }) !== JSON.stringify(next)) {
      this.filterForm.patchValue(next, { emitEvent: false });
    }
  }

  private applyForm(): void {
    const value = this.filterForm.getRawValue();
    this.rangeInvalid.set(!!value.from && !!value.to && value.from > value.to);
    if (this.rangeInvalid()) return;
    this.navigate(
      withChange(this.filters(), {
        from: value.from,
        to: value.to,
        categoryId: value.categoryId,
        type: value.type as TransactionFilters['type'],
        currency: value.currency as TransactionFilters['currency'],
        search: value.search.trim(),
      }),
    );
  }

  private navigate(filters: TransactionFilters, replaceUrl = false): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: filtersToParams(filters),
      replaceUrl,
    });
  }

  protected clearFilters(): void {
    this.rangeInvalid.set(false);
    this.navigate({ ...EMPTY_FILTERS, sort: this.filters().sort, pageSize: this.filters().pageSize });
  }

  protected sortIcon(column: 'date' | 'amount'): string {
    const direction = sortDirection(this.filters().sort, column);
    return direction === 'ascending' ? '▲' : direction === 'descending' ? '▼' : '↕';
  }

  protected sortBy(column: 'date' | 'amount'): void {
    this.navigate(withChange(this.filters(), { sort: nextSort(this.filters().sort, column) }));
  }

  protected goToPage(page: number): void {
    this.navigate(withChange(this.filters(), { page: Math.min(Math.max(1, page), this.pages()) }));
  }

  protected changePageSize(event: Event): void {
    const pageSize = Number((event.target as HTMLSelectElement).value);
    this.navigate(withChange(this.filters(), { pageSize }));
  }

  protected retry(): void {
    this.reload$.next();
  }

  // ---- write actions (Manager only; the API enforces it, the buttons are just hidden) ----

  protected openForm(): void {
    this.notice.set(null);
    this.showForm.set(true);
  }

  protected onCreated(): void {
    this.showForm.set(false);
    this.notice.set('İşlem eklendi.');
    this.reload$.next();
  }

  protected askDelete(id: string): void {
    this.deleteError.set(null);
    this.notice.set(null);
    this.confirmingId.set(id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(item: Transaction): void {
    this.deletingId.set(item.id);
    this.deleteError.set(null);
    this.api.delete(item.id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.notice.set('İşlem silindi.');
        this.reload$.next();
      },
      error: (error: unknown) => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.deleteError.set(problemMessage(error, 'İşlem silinemedi.'));
      },
    });
  }
}
