import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin, map, of, switchMap } from 'rxjs';
import { FxCurrency, RatesApi, addDays } from '../../core/api/rates-api.service';
import {
  CURRENCY_LABELS,
  DIRECTION_TEXT,
  RateCardData,
  computeChange,
  formatChange,
  formatDate,
  formatRate,
  sourceLine,
} from './rates.logic';

const CURRENCIES: FxCurrency[] = ['USD', 'EUR'];

@Component({
  selector: 'app-rate-cards',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './rate-cards.html',
  styleUrl: './rate-cards.scss',
})
export class RateCards implements OnInit {
  private readonly api = inject(RatesApi);
  private readonly destroyRef = inject(DestroyRef);

  readonly compact = input(false);

  protected readonly state = signal<'loading' | 'ready' | 'empty' | 'error'>('loading');
  protected readonly cards = signal<RateCardData[]>([]);

  protected readonly labels = CURRENCY_LABELS;
  protected readonly directionText = DIRECTION_TEXT;
  protected readonly formatRate = formatRate;
  protected readonly formatDate = formatDate;
  protected readonly formatChange = formatChange;
  protected readonly sourceLine = sourceLine;

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.state.set('loading');
    forkJoin(
      CURRENCIES.map((currency) =>
        this.api.latest(currency).pipe(
          // The day before the latest published one; on-or-before then returns the previous published day.
          switchMap((rate) =>
            rate
              ? this.api.onOrBefore(currency, addDays(rate.date, -1)).pipe(
                  map((previous): RateCardData => ({ currency, rate, change: computeChange(rate, previous) })),
                )
              : of(null),
          ),
        ),
      ),
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (results) => {
          const cards = results.filter((card): card is RateCardData => card !== null);
          this.cards.set(cards);
          this.state.set(cards.length === 0 ? 'empty' : 'ready');
        },
        error: () => this.state.set('error'),
      });
  }
}
