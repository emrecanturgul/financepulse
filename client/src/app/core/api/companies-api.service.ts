import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface Company {
  id: string;
  name: string;
  taxNumber: string | null;
  baseCurrency: string;
  createdAt: string;
}

export interface UpdateCompanyRequest {
  name: string;
  taxNumber: string | null;
}

@Injectable({ providedIn: 'root' })
export class CompaniesApi {
  private readonly http = inject(HttpClient);

  getMine(): Observable<Company> {
    return this.http.get<Company>('/api/companies/me');
  }

  updateMine(request: UpdateCompanyRequest): Observable<Company> {
    return this.http.put<Company>('/api/companies/me', request);
  }
}
