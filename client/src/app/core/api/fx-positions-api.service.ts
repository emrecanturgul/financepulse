import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { FxCurrency } from './rates-api.service';

export type FxPositionKind = 'Liability' | 'Asset';

/** Valuation fields are null when no rate exists for the currency yet. */
export interface FxPosition {
  id: string;
  kind: FxPositionKind;
  amount: number;
  currency: FxCurrency;
  counterparty: string | null;
  dueDate: string | null; // ISO yyyy-MM-dd
  rateUsed: number | null;
  rateDate: string | null;
  valueTry: number | null;
}

export interface FxCurrencySummary {
  currency: FxCurrency;
  liabilities: number;
  assets: number;
  net: number;
  rateDate: string | null;
  netTry: number | null;
}

export interface FxSummary {
  byCurrency: FxCurrencySummary[];
  totalNetTry: number | null;
}

export interface CreateFxPositionRequest {
  kind: FxPositionKind;
  amount: number;
  currency: FxCurrency;
  counterparty?: string;
  dueDate?: string;
}

@Injectable({ providedIn: 'root' })
export class FxPositionsApi {
  private readonly http = inject(HttpClient);

  list(): Observable<FxPosition[]> {
    return this.http.get<FxPosition[]>('/api/fx-positions');
  }

  summary(): Observable<FxSummary> {
    return this.http.get<FxSummary>('/api/fx-positions/summary');
  }

  create(request: CreateFxPositionRequest): Observable<FxPosition> {
    return this.http.post<FxPosition>('/api/fx-positions', request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/fx-positions/${encodeURIComponent(id)}`);
  }
}
