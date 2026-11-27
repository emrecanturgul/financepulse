import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { FxPositionsApi } from './fx-positions-api.service';
import { ReportsApi } from './reports-api.service';

describe('ReportsApi and FxPositionsApi', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('summary sends groupBy and leaves empty range parts out', () => {
    TestBed.inject(ReportsApi).summary({ from: '2026-01-01' }, 'week').subscribe();
    const req = http.expectOne((r) => r.url === '/api/reports/summary');
    expect(req.request.params.keys().sort()).toEqual(['from', 'groupBy']);
    expect(req.request.params.get('groupBy')).toBe('week');
    req.flush({});
  });

  it('summary defaults to month and no dates', () => {
    TestBed.inject(ReportsApi).summary().subscribe();
    const req = http.expectOne((r) => r.url === '/api/reports/summary');
    expect(req.request.params.keys()).toEqual(['groupBy']);
    expect(req.request.params.get('groupBy')).toBe('month');
    req.flush({});
  });

  it('categories sends the type, Expense by default', () => {
    const api = TestBed.inject(ReportsApi);
    api.categories().subscribe();
    const first = http.expectOne((r) => r.url === '/api/reports/categories');
    expect(first.request.params.get('type')).toBe('Expense');
    first.flush({});

    api.categories({ from: '2026-01-01', to: '2026-02-01' }, 'Income').subscribe();
    const second = http.expectOne((r) => r.url === '/api/reports/categories');
    expect(second.request.params.get('type')).toBe('Income');
    expect(second.request.params.get('to')).toBe('2026-02-01');
    second.flush({});
  });

  it('fx positions: list, summary, create and delete', () => {
    const api = TestBed.inject(FxPositionsApi);
    api.list().subscribe();
    http.expectOne({ method: 'GET', url: '/api/fx-positions' }).flush([]);
    api.summary().subscribe();
    http.expectOne({ method: 'GET', url: '/api/fx-positions/summary' }).flush({ byCurrency: [], totalNetTry: null });

    const body = { kind: 'Liability' as const, amount: 1000.5, currency: 'USD' as const, counterparty: 'Acme', dueDate: '2026-12-31' };
    api.create(body).subscribe();
    const create = http.expectOne({ method: 'POST', url: '/api/fx-positions' });
    expect(create.request.body).toEqual(body);
    create.flush({});

    api.delete('p1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/fx-positions/p1' }).flush(null, { status: 204, statusText: 'No Content' });
  });
});
