import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type CategoryType = 'Income' | 'Expense';

export const CATEGORY_TYPE_LABELS: Record<CategoryType, string> = { Income: 'Gelir', Expense: 'Gider' };

export interface Category {
  id: string;
  name: string;
  type: CategoryType;
}

@Injectable({ providedIn: 'root' })
export class CategoriesApi {
  private readonly http = inject(HttpClient);

  list(): Observable<Category[]> {
    return this.http.get<Category[]>('/api/categories');
  }

  create(request: { name: string; type: CategoryType }): Observable<Category> {
    return this.http.post<Category>('/api/categories', request);
  }

  /** The type cannot change, so only the name is sent. */
  rename(id: string, name: string): Observable<Category> {
    return this.http.put<Category>(`/api/categories/${encodeURIComponent(id)}`, { name });
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`/api/categories/${encodeURIComponent(id)}`);
  }
}
