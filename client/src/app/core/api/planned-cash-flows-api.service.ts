import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CategoryType } from './categories-api.service';

export type Frequency = 'Once' | 'Weekly' | 'Monthly' | 'Yearly';
export type PlannedCurrency = 'TRY' | 'USD' | 'EUR';

export interface PlannedCashFlow {
  id: string;
  categoryId: string;
  categoryName: string;
  type: CategoryType;
  description: string;
  amount: number;
  currency: PlannedCurrency;
  frequency: Frequency;
  startDate: string;
  endDate: string | null;
}

export interface CreatePlannedCashFlowRequest {
  categoryId: string;
  description: string;
  amount: number;
  currency: PlannedCurrency;
  frequency: Frequency;
  startDate: string;
  endDate: string | null;
}

export interface UpcomingItem {
  plannedCashFlowId: string;
  date: string;
  description: string;
  categoryName: string;
  type: CategoryType;
  amount: number;
  currency: PlannedCurrency;
}

@Injectable({ providedIn: 'root' })
export class PlannedCashFlowsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<PlannedCashFlow[]> {
    return this.http.get<PlannedCashFlow[]>('/api/planned-cash-flows');
  }

  create(request: CreatePlannedCashFlowRequest): Observable<PlannedCashFlow> {
    return this.http.post<PlannedCashFlow>('/api/planned-cash-flows', request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/planned-cash-flows/${encodeURIComponent(id)}`);
  }

  /** Without a range the server answers for the next 90 days. */
  upcoming(range?: { from?: string; to?: string }): Observable<UpcomingItem[]> {
    let params = new HttpParams();
    if (range?.from) params = params.set('from', range.from);
    if (range?.to) params = params.set('to', range.to);
    return this.http.get<UpcomingItem[]>('/api/planned-cash-flows/upcoming', { params });
  }
}
