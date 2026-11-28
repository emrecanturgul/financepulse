import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subscription, forkJoin, map, of, switchMap } from 'rxjs';
import { ExchangeRate, FxCurrency, RatesApi, addDays } from '../../core/api/rates-api.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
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
  private readonly realtime = inject(RealtimeService);
  private readonly destroyRef = inject(DestroyRef);
  private request: Subscription | null = null;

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
    this.realtime.ratesUpdated$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((message) => this.applyLive(message.rates));
    // Updates sent while the socket was down are lost, so fetch once more.
    this.realtime.reconnected$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.load(true));
  }

  /** Swaps the new values into the cards without a request; falls back to a fetch when a card is missing. */
  private applyLive(rates: ExchangeRate[]): void {
    const current = this.cards();
    const incoming = CURRENCIES.map((c) => rates.find((r) => r.currency === c)).filter((r) => !!r);
    if (incoming.length === 0) return;
    if (this.state() !== 'ready' || incoming.some((rate) => !current.some((c) => c.currency === rate.currency))) {
      this.load(true);
      return;
    }
    this.cards.set(
      current.map((card) => {
        const rate = incoming.find((r) => r.currency === card.currency);
        if (!rate || rate.date < card.rate.date) return card;
        // A newer publish day makes the card's old rate the previous one.
        const previous = rate.date > card.rate.date ? card.rate : card.previous;
        return { currency: card.currency, rate, previous, change: computeChange(rate, previous) };
      }),
    );
  }

  /** Silent loads keep what is on screen while the request runs and when it fails. */
  protected load(silent = false): void {
    this.request?.unsubscribe();
    if (!silent || this.state() !== 'ready') this.state.set('loading');
    this.request = this.api
      .current()
      .pipe(
        switchMap((rates) => {
          const wanted = CURRENCIES.map((c) => rates.find((r) => r.currency === c)).filter((r) => !!r);
          if (wanted.length === 0) return of<RateCardData[]>([]);
          // The day before the latest published one; on-or-before then returns the previous published day.
          return forkJoin(
            wanted.map((rate) =>
              this.api.onOrBefore(rate.currency, addDays(rate.date, -1)).pipe(
                map((previous): RateCardData => ({ currency: rate.currency, rate, previous, change: computeChange(rate, previous) })),
              ),
            ),
          );
        }),
      )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (cards) => {
          this.cards.set(cards);
          this.state.set(cards.length === 0 ? 'empty' : 'ready');
        },
        error: () => {
          if (!silent || this.state() !== 'ready') this.state.set('error');
        },
      });
  }
}
