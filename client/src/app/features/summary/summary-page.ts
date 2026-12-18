import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, OnInit, WritableSignal, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { NgxEchartsDirective, provideEchartsCore } from 'ngx-echarts';
import { Observable, Subscription, forkJoin } from 'rxjs';
import { FxPosition, FxPositionsApi, FxSummary } from '../../core/api/fx-positions-api.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { CategoryBreakdown, ReportsApi, SummaryReport } from '../../core/api/reports-api.service';
import { echarts } from '../rates/echarts-setup';
import { RateCards } from '../rates/rate-cards';
import {
  CHANGE_ARROW,
  NET_POSITION_TEXT,
  buildSummaryOption,
  changeText,
  chartSummary,
  exposureSentence,
  formatShare,
  formatTry,
  fxExposure,
  groupCategories,
  hasNoActivity,
  isGoodChange,
  kpiChange,
  monthPair,
  netPosition,
  readSummaryColors,
} from './summary.logic';

/** Every widget loads on its own, so one failing request leaves the rest of the page usable. */
type Load<T> = { status: 'loading' } | { status: 'error' } | { status: 'ready'; data: T };

interface FxData {
  summary: FxSummary;
  positions: FxPosition[];
}

interface Kpi {
  label: string;
  value: number;
  note: string;
  tone: 'good' | 'bad' | 'neutral';
  arrow: string;
}

@Component({
  selector: 'app-summary-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RateCards, RouterLink, NgxEchartsDirective],
  providers: [provideEchartsCore({ echarts })],
  templateUrl: './summary-page.html',
  styleUrl: './summary-page.scss',
})
export class SummaryPage implements OnInit {
  private readonly reports = inject(ReportsApi);
  private readonly fxApi = inject(FxPositionsApi);
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);
  private fxRequest: Subscription | null = null;
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly summary = signal<Load<SummaryReport>>({ status: 'loading' });
  protected readonly breakdown = signal<Load<CategoryBreakdown>>({ status: 'loading' });
  protected readonly fx = signal<Load<FxData>>({ status: 'loading' });

  protected readonly formatTry = formatTry;
  protected readonly formatShare = formatShare;
  protected readonly netText = NET_POSITION_TEXT;

  protected readonly report = computed(() => {
    const state = this.summary();
    return state.status === 'ready' ? state.data : null;
  });
  protected readonly isEmpty = computed(() => {
    const report = this.report();
    return !!report && hasNoActivity(report.totals, report.buckets);
  });

  protected readonly kpis = computed<Kpi[]>(() => {
    const report = this.report();
    const pair = report ? monthPair(report.buckets) : null;
    if (!pair) return [];
    const { current, previous } = pair;
    const card = (label: string, value: number, prev: number | null, higherIsBetter: boolean, asPercent: boolean): Kpi => {
      const change = prev === null ? null : kpiChange(value, prev);
      const good = change ? isGoodChange(change.direction, higherIsBetter) : null;
      return {
        label,
        value,
        note: changeText(change, asPercent),
        tone: good === null ? 'neutral' : good ? 'good' : 'bad',
        arrow: change ? CHANGE_ARROW[change.direction] : '',
      };
    };
    return [
      card('Bu ay gelir', current.income, previous?.income ?? null, true, true),
      card('Bu ay gider', current.expense, previous?.expense ?? null, false, true),
      card('Bu ay net', current.net, previous?.net ?? null, true, false),
    ];
  });

  protected readonly chartOption = computed(() =>
    buildSummaryOption(this.report()?.buckets ?? [], readSummaryColors(this.host.nativeElement)),
  );
  protected readonly chartLabel = computed(() => chartSummary(this.report()?.buckets ?? []));

  protected readonly rows = computed(() => {
    const state = this.breakdown();
    return state.status === 'ready' ? groupCategories(state.data.items) : [];
  });

  protected readonly fxView = computed(() => {
    const state = this.fx();
    if (state.status !== 'ready') return null;
    const exposure = fxExposure(state.data.positions);
    return {
      total: state.data.summary.totalNetTry,
      net: netPosition(state.data.summary.totalNetTry),
      sentence: exposureSentence(exposure),
      unvalued: exposure.unvaluedCount,
      hasPositions: state.data.positions.length > 0,
    };
  });

  ngOnInit(): void {
    this.loadSummary();
    this.loadBreakdown();
    this.loadFx();
    // The FX widget is valued at the latest rates, so a new rate refetches it quietly.
    this.realtime.ratesUpdated$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.loadFx(true));
    // After a reconnect anything may have changed while the socket was down.
    this.realtime.reconnected$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.loadSummary(true);
      this.loadBreakdown(true);
      this.loadFx(true);
    });
  }

  protected loadSummary(silent = false): void {
    this.run(this.reports.summary(), this.summary, silent);
  }

  protected loadBreakdown(silent = false): void {
    this.run(this.reports.categories(), this.breakdown, silent);
  }

  protected loadFx(silent = false): void {
    this.fxRequest?.unsubscribe();
    this.fxRequest = this.run(
      forkJoin({ summary: this.fxApi.summary(), positions: this.fxApi.list() }),
      this.fx,
      silent,
    );
  }

  /** A silent run keeps the current data on screen while loading and when the request fails. */
  private run<T>(source: Observable<T>, target: WritableSignal<Load<T>>, silent = false): Subscription {
    if (!silent || target().status !== 'ready') target.set({ status: 'loading' });
    return source.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (data) => target.set({ status: 'ready', data }),
      error: () => {
        if (!silent || target().status !== 'ready') target.set({ status: 'error' });
      },
    });
  }
}
