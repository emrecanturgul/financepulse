import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CategoryType } from './categories-api.service';

export type TransactionCurrency = 'TRY' | 'USD' | 'EUR';
export type TransactionSort = 'date' | '-date' | 'amount' | '-amount';

export interface Transaction {
  id: string;
  date: string; // ISO yyyy-MM-dd
  categoryId: string;
  categoryName: string;
  type: CategoryType;
  amount: number;
  currency: TransactionCurrency;
  amountTry: number;
  exchangeRateUsed: number | null;
  description: string | null;
}

export interface TransactionPage {
  items: Transaction[];
  page: number;
  pageSize: number;
  totalCount: number;
}

/** Query of GET /api/transactions; every part is optional on the wire. */
export interface TransactionQuery {
  from?: string;
  to?: string;
  categoryId?: string;
  type?: CategoryType;
  currency?: TransactionCurrency;
  search?: string;
  sort?: TransactionSort;
  page?: number;
  pageSize?: number;
}

export interface CreateTransactionRequest {
  categoryId: string;
  date: string;
  amount: number;
  currency: TransactionCurrency;
  description?: string;
}

@Injectable({ providedIn: 'root' })
export class TransactionsApi {
  private readonly http = inject(HttpClient);

  list(query: TransactionQuery): Observable<TransactionPage> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      // Numbers go out as invariant text; empty values are left out.
      if (value !== undefined && value !== null && value !== '') params = params.set(key, String(value));
    }
    return this.http.get<TransactionPage>('/api/transactions', { params });
  }

  create(request: CreateTransactionRequest): Observable<Transaction> {
    return this.http.post<Transaction>('/api/transactions', request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/transactions/${encodeURIComponent(id)}`);
  }
}
