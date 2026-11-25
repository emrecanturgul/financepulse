import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgxEchartsDirective, provideEchartsCore } from 'ngx-echarts';
import { Subscription } from 'rxjs';
import { ExchangeRate, FxCurrency, RatesApi, toIsoDate } from '../../core/api/rates-api.service';
import { echarts } from './echarts-setup';
import { RateCards } from './rate-cards';
import { CURRENCY_LABELS, RANGES, RangeKey, buildHistoryOption, rangeFrom, readChartColors } from './rates.logic';

@Component({
  selector: 'app-rates-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RateCards, NgxEchartsDirective],
  providers: [provideEchartsCore({ echarts })],
  templateUrl: './rates-page.html',
  styleUrl: './rates-page.scss',
})
export class RatesPage implements OnInit {
  private readonly api = inject(RatesApi);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly currencies = Object.entries(CURRENCY_LABELS).map(([code, label]) => ({
    code: code as FxCurrency,
    label,
  }));
  protected readonly ranges = RANGES;

  protected readonly currency = signal<FxCurrency>('USD');
  protected readonly range = signal<RangeKey>('1Y');
  protected readonly state = signal<'loading' | 'ready' | 'empty' | 'error'>('loading');
  private readonly rows = signal<ExchangeRate[]>([]);

  protected readonly option = computed(() =>
    buildHistoryOption(this.rows(), readChartColors(this.host.nativeElement)),
  );
  protected readonly summary = computed(
    () => `${CURRENCY_LABELS[this.currency()]} alış ve satış kuru geçmişi, ${this.rows().length} yayın günü.`,
  );

  private request: Subscription | null = null;

  ngOnInit(): void {
    this.load();
  }

  protected selectCurrency(currency: FxCurrency): void {
    this.currency.set(currency);
    this.load();
  }

  protected selectRange(range: RangeKey): void {
    this.range.set(range);
    this.load();
  }

  protected load(): void {
    // A newer choice cancels the older request so a slow answer cannot overwrite it.
    this.request?.unsubscribe();
    this.state.set('loading');
    const today = new Date();
    this.request = this.api
      .history(this.currency(), rangeFrom(this.range(), today), toIsoDate(today))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (rows) => {
          this.rows.set(rows);
          this.state.set(rows.length === 0 ? 'empty' : 'ready');
        },
        error: () => this.state.set('error'),
      });
  }
}
