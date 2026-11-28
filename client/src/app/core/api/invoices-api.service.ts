import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CounterpartyKind } from './counterparties-api.service';
import { PlannedCurrency } from './planned-cash-flows-api.service';

export type InvoiceStatus = 'open' | 'paid' | 'overdue';

export interface Invoice {
  id: string;
  counterpartyId: string;
  counterpartyName: string;
  kind: CounterpartyKind;
  number: string;
  amount: number;
  currency: PlannedCurrency;
  issueDate: string;
  dueDate: string;
  paidDate: string | null;
  /** Days paid after the due date (negative = early); null while unpaid. */
  delayDays: number | null;
  isOverdue: boolean;
}

export interface InvoicePage {
  items: Invoice[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface InvoiceQuery {
  counterpartyId?: string;
  status?: InvoiceStatus;
  page?: number;
  pageSize?: number;
}

export interface CreateInvoiceRequest {
  counterpartyId: string;
  number: string;
  amount: number;
  currency: PlannedCurrency;
  issueDate: string;
  dueDate: string;
}

@Injectable({ providedIn: 'root' })
export class InvoicesApi {
  private readonly http = inject(HttpClient);

  list(query: InvoiceQuery = {}): Observable<InvoicePage> {
    let params = new HttpParams();
    if (query.counterpartyId) params = params.set('counterpartyId', query.counterpartyId);
    if (query.status) params = params.set('status', query.status);
    if (query.page) params = params.set('page', String(query.page));
    if (query.pageSize) params = params.set('pageSize', String(query.pageSize));
    return this.http.get<InvoicePage>('/api/invoices', { params });
  }

  create(request: CreateInvoiceRequest): Observable<Invoice> {
    return this.http.post<Invoice>('/api/invoices', request);
  }

  pay(id: string, paidDate: string): Observable<Invoice> {
    return this.http.post<Invoice>(`/api/invoices/${encodeURIComponent(id)}/pay`, { paidDate });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/invoices/${encodeURIComponent(id)}`);
  }
}
