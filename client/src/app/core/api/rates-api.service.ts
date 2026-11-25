import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, map, of, throwError } from 'rxjs';

export type FxCurrency = 'USD' | 'EUR';

/** Mirrors ExchangeRateResponse of the API (the currency enum is serialized as a string). */
export interface ExchangeRate {
  currency: FxCurrency;
  date: string; // ISO yyyy-MM-dd
  buyingRate: number;
  sellingRate: number;
  source: string;
}

/** Local calendar date as ISO text; toISOString would shift the day on UTC+3 evenings. */
export function toIsoDate(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

export function addDays(iso: string, days: number): string {
  const [year, month, day] = iso.split('-').map(Number);
  return toIsoDate(new Date(year, month - 1, day + days));
}

@Injectable({ providedIn: 'root' })
export class RatesApi {
  private readonly http = inject(HttpClient);

  /**
   * Latest published rate, or null when nothing was imported yet.
   * The single place to switch to GET /api/exchange-rates/current once it exists.
   */
  latest(currency: FxCurrency): Observable<ExchangeRate | null> {
    return this.onOrBefore(currency, toIsoDate(new Date()));
  }

  /** Last published rate on or before the date (weekends and holidays fall back); null on 404. */
  onOrBefore(currency: FxCurrency, date: string): Observable<ExchangeRate | null> {
    const params = new HttpParams().set('currency', currency).set('date', date);
    return this.http.get<ExchangeRate>('/api/exchange-rates/on-or-before', { params }).pipe(
      map((rate): ExchangeRate | null => rate),
      catchError((error: unknown) =>
        error instanceof HttpErrorResponse && error.status === 404 ? of(null) : throwError(() => error),
      ),
    );
  }

  /** Published days between the dates, ordered by date. */
  history(currency: FxCurrency, from: string, to: string): Observable<ExchangeRate[]> {
    const params = new HttpParams().set('currency', currency).set('from', from).set('to', to);
    return this.http.get<ExchangeRate[]>('/api/exchange-rates', { params });
  }
}
