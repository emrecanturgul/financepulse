import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface CashPosition {
  /** Null until the manager sets it. */
  openingBalance: number | null;
  openingBalanceDate: string | null;
  minimumCashBuffer: number;
}

export interface UpdateCashPositionRequest {
  openingBalance: number;
  openingBalanceDate: string;
  minimumCashBuffer: number;
}

@Injectable({ providedIn: 'root' })
export class CashPositionApi {
  private readonly http = inject(HttpClient);

  get(): Observable<CashPosition> {
    return this.http.get<CashPosition>('/api/companies/me/cash-position');
  }

  update(request: UpdateCashPositionRequest): Observable<CashPosition> {
    return this.http.put<CashPosition>('/api/companies/me/cash-position', request);
  }
}
