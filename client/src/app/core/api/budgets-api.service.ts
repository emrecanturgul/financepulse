import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface Budget {
  id: string;
  categoryId: string;
  categoryName: string;
  /** YYYY-MM */
  month: string;
  amount: number;
}

export interface BudgetUsageItem {
  budgetId: string;
  categoryId: string;
  categoryName: string;
  budget: number;
  spent: number;
  /** Negative when the budget is exceeded. */
  remaining: number;
  /** spent / budget as a ratio (1 = 100%). */
  usage: number;
}

export interface BudgetUsage {
  month: string;
  totalBudget: number;
  totalSpent: number;
  items: BudgetUsageItem[];
}

export interface SetBudgetRequest {
  categoryId: string;
  month: string;
  amount: number;
}

@Injectable({ providedIn: 'root' })
export class BudgetsApi {
  private readonly http = inject(HttpClient);

  list(month: string): Observable<Budget[]> {
    return this.http.get<Budget[]>('/api/budgets', { params: new HttpParams().set('month', month) });
  }

  usage(month: string): Observable<BudgetUsage> {
    return this.http.get<BudgetUsage>('/api/budgets/usage', { params: new HttpParams().set('month', month) });
  }

  /** Upsert: creates the budget of that category and month or updates it. */
  set(request: SetBudgetRequest): Observable<Budget> {
    return this.http.put<Budget>('/api/budgets', request);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/budgets/${encodeURIComponent(id)}`);
  }
}
