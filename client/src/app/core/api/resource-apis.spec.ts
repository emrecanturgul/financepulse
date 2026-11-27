import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CategoriesApi } from './categories-api.service';
import { CompaniesApi } from './companies-api.service';
import { TransactionsApi } from './transactions-api.service';

const noContent = { status: 204, statusText: 'No Content' };

describe('resource API clients', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('CategoriesApi', () => {
    it('lists, creates, renames (name only) and deletes', () => {
      const api = TestBed.inject(CategoriesApi);
      const category = { id: 'c1', name: 'Satış', type: 'Income' as const };

      api.list().subscribe();
      http.expectOne({ method: 'GET', url: '/api/categories' }).flush([category]);

      api.create({ name: 'Satış', type: 'Income' }).subscribe();
      const create = http.expectOne({ method: 'POST', url: '/api/categories' });
      expect(create.request.body).toEqual({ name: 'Satış', type: 'Income' });
      create.flush(category);

      api.rename('c1', 'Perakende satış').subscribe();
      const rename = http.expectOne({ method: 'PUT', url: '/api/categories/c1' });
      expect(rename.request.body).toEqual({ name: 'Perakende satış' });
      rename.flush(category);

      api.delete('c1').subscribe();
      http.expectOne({ method: 'DELETE', url: '/api/categories/c1' }).flush(null, noContent);
    });
  });

  describe('TransactionsApi', () => {
    it('sends only the filled query parts, numbers as invariant text', () => {
      const api = TestBed.inject(TransactionsApi);
      api
        .list({ from: '2026-01-01', to: '', categoryId: undefined, search: 'kira', sort: '-amount', page: 2, pageSize: 25 })
        .subscribe();
      const req = http.expectOne((r) => r.url === '/api/transactions');
      expect(req.request.params.keys().sort()).toEqual(['from', 'page', 'pageSize', 'search', 'sort']);
      expect(req.request.params.get('page')).toBe('2');
      expect(req.request.params.get('sort')).toBe('-amount');
      req.flush({ items: [], page: 2, pageSize: 25, totalCount: 0 });
    });

    it('posts a new transaction and deletes by id', () => {
      const api = TestBed.inject(TransactionsApi);
      const body = { categoryId: 'c1', date: '2026-11-20', amount: 1234.5, currency: 'USD' as const, description: 'Fatura' };
      api.create(body).subscribe();
      const create = http.expectOne({ method: 'POST', url: '/api/transactions' });
      expect(create.request.body).toEqual(body);
      create.flush({});

      api.delete('t1').subscribe();
      http.expectOne({ method: 'DELETE', url: '/api/transactions/t1' }).flush(null, noContent);
    });
  });

  describe('CompaniesApi', () => {
    it('reads and updates the own company', () => {
      const api = TestBed.inject(CompaniesApi);
      api.getMine().subscribe();
      http.expectOne({ method: 'GET', url: '/api/companies/me' }).flush({});

      api.updateMine({ name: 'Acme', taxNumber: null }).subscribe();
      const put = http.expectOne({ method: 'PUT', url: '/api/companies/me' });
      expect(put.request.body).toEqual({ name: 'Acme', taxNumber: null });
      put.flush({});
    });
  });
});
