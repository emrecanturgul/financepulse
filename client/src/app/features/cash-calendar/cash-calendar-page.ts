import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { CATEGORY_TYPE_LABELS, CategoriesApi, Category } from '../../core/api/categories-api.service';
import {
  PlannedCashFlow,
  PlannedCashFlowsApi,
  UpcomingItem,
} from '../../core/api/planned-cash-flows-api.service';
import { problemMessage } from '../../core/api/problem-details';
import { AuthService } from '../../core/auth/auth.service';
import { WidgetState } from '../../shared/widget-state';
import { formatMoney, formatShortDate } from '../transactions/transactions.logic';
import { FREQUENCY_LABELS, groupByWeek, weekLabel } from './cash-calendar.logic';
import { PlannedFlowForm } from './planned-flow-form';

@Component({
  selector: 'app-cash-calendar-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, PlannedFlowForm],
  templateUrl: './cash-calendar-page.html',
})
export class CashCalendarPage implements OnInit {
  private readonly api = inject(PlannedCashFlowsApi);
  private readonly categoriesApi = inject(CategoriesApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);

  protected readonly typeLabels = CATEGORY_TYPE_LABELS;
  protected readonly frequencyLabels = FREQUENCY_LABELS;
  protected readonly formatMoney = formatMoney;
  protected readonly formatShortDate = formatShortDate;
  protected readonly weekLabel = weekLabel;

  protected readonly flows = signal<PlannedCashFlow[]>([]);
  protected readonly flowsState = signal<WidgetState>('loading');
  protected readonly upcoming = signal<UpcomingItem[]>([]);
  protected readonly upcomingState = signal<WidgetState>('loading');
  protected readonly weeks = computed(() => groupByWeek(this.upcoming()));
  protected readonly categories = signal<Category[]>([]);
  protected readonly categoriesLoaded = signal(false);

  protected readonly showForm = signal(false);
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
    this.loadFlows();
    this.loadUpcoming();
  }

  protected loadFlows(): void {
    this.flowsState.set('loading');
    this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          this.flows.set(list);
          this.flowsState.set(list.length === 0 ? 'empty' : 'ready');
        },
        error: () => this.flowsState.set('error'),
      });
  }

  protected loadUpcoming(): void {
    this.upcomingState.set('loading');
    this.api
      .upcoming()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          this.upcoming.set(list);
          this.upcomingState.set(list.length === 0 ? 'empty' : 'ready');
        },
        error: () => this.upcomingState.set('error'),
      });
  }

  protected openForm(): void {
    this.notice.set(null);
    this.showForm.set(true);
  }

  protected onCreated(): void {
    this.showForm.set(false);
    this.notice.set('Planlı kalem eklendi.');
    this.loadFlows();
    this.loadUpcoming();
  }

  protected askDelete(id: string): void {
    this.deleteError.set(null);
    this.notice.set(null);
    this.confirmingId.set(id);
  }

  protected cancelDelete(): void {
    this.confirmingId.set(null);
  }

  protected confirmDelete(item: PlannedCashFlow): void {
    this.deletingId.set(item.id);
    this.deleteError.set(null);
    this.api.delete(item.id).subscribe({
      next: () => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.notice.set('Planlı kalem silindi.');
        this.loadFlows();
        this.loadUpcoming();
      },
      error: (error: unknown) => {
        this.deletingId.set(null);
        this.confirmingId.set(null);
        this.deleteError.set(problemMessage(error, 'Planlı kalem silinemedi.'));
      },
    });
  }
}
