import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CategoryType } from './categories-api.service';

export type ReportGroupBy = 'month' | 'week' | 'day';

/** Range of a report; both ends are optional (the API defaults to the last 12 calendar months). */
export interface ReportRange {
  from?: string;
  to?: string;
}

export interface SummaryBucket {
  start: string; // ISO yyyy-MM-dd
  end: string;
  income: number;
  expense: number; // positive
  net: number;
}

export interface SummaryReport {
  from: string;
  to: string;
  groupBy: ReportGroupBy;
  totals: { income: number; expense: number; net: number };
  buckets: SummaryBucket[];
}

export interface CategoryBreakdownItem {
  categoryId: string;
  categoryName: string;
  amount: number;
  share: number; // 0..1
  transactionCount: number;
}

export interface CategoryBreakdown {
  from: string;
  to: string;
  type: CategoryType;
  total: number;
  items: CategoryBreakdownItem[];
}

/** All amounts are TRY (AmountTry of the transactions). */
@Injectable({ providedIn: 'root' })
export class ReportsApi {
  private readonly http = inject(HttpClient);

  summary(range: ReportRange = {}, groupBy: ReportGroupBy = 'month'): Observable<SummaryReport> {
    return this.http.get<SummaryReport>('/api/reports/summary', { params: this.params(range).set('groupBy', groupBy) });
  }

  categories(range: ReportRange = {}, type: CategoryType = 'Expense'): Observable<CategoryBreakdown> {
    return this.http.get<CategoryBreakdown>('/api/reports/categories', { params: this.params(range).set('type', type) });
  }

  private params(range: ReportRange): HttpParams {
    let params = new HttpParams();
    if (range.from) params = params.set('from', range.from);
    if (range.to) params = params.set('to', range.to);
    return params;
  }
}
