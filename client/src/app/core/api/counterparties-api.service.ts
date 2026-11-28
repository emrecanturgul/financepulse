import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type CounterpartyKind = 'Customer' | 'Supplier';

export interface Counterparty {
  id: string;
  name: string;
  kind: CounterpartyKind;
  taxNumber: string | null;
  openInvoiceCount: number;
  /** Over paid invoices; null while none is paid. Positive means late. */
  averageDelayDays: number | null;
}

export interface CreateCounterpartyRequest {
  name: string;
  kind: CounterpartyKind;
  taxNumber: string | null;
}

@Injectable({ providedIn: 'root' })
export class CounterpartiesApi {
  private readonly http = inject(HttpClient);

  list(kind?: CounterpartyKind): Observable<Counterparty[]> {
    let params = new HttpParams();
    if (kind) params = params.set('kind', kind);
    return this.http.get<Counterparty[]>('/api/counterparties', { params });
  }

  create(request: CreateCounterpartyRequest): Observable<Counterparty> {
    return this.http.post<Counterparty>('/api/counterparties', request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/counterparties/${encodeURIComponent(id)}`);
  }
}
