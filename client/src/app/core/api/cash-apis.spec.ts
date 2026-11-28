import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BudgetsApi } from './budgets-api.service';
import { CashPositionApi } from './cash-position-api.service';
import { CounterpartiesApi } from './counterparties-api.service';
import { InvoicesApi } from './invoices-api.service';
import { PlannedCashFlowsApi } from './planned-cash-flows-api.service';

const noContent = { status: 204, statusText: 'No Content' };

describe('cash planning API clients', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CashPositionApi reads and replaces the cash position', () => {
    const api = TestBed.inject(CashPositionApi);
    api.get().subscribe();
    http
      .expectOne({ method: 'GET', url: '/api/companies/me/cash-position' })
      .flush({ openingBalance: null, openingBalanceDate: null, minimumCashBuffer: 0 });

    const body = { openingBalance: -1500.5, openingBalanceDate: '2026-11-01', minimumCashBuffer: 20000 };
    api.update(body).subscribe();
    const put = http.expectOne({ method: 'PUT', url: '/api/companies/me/cash-position' });
    expect(put.request.body).toEqual(body);
    put.flush(body);
  });

  it('PlannedCashFlowsApi lists, creates, deletes and asks for upcoming with an optional range', () => {
    const api = TestBed.inject(PlannedCashFlowsApi);
    api.list().subscribe();
    http.expectOne({ method: 'GET', url: '/api/planned-cash-flows' }).flush([]);

    const body = {
      categoryId: 'c1',
      description: 'Kira',
      amount: 25000,
      currency: 'TRY' as const,
      frequency: 'Monthly' as const,
      startDate: '2026-12-01',
      endDate: null,
    };
    api.create(body).subscribe();
    const post = http.expectOne({ method: 'POST', url: '/api/planned-cash-flows' });
    expect(post.request.body).toEqual(body);
    post.flush({});

    api.delete('p1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/planned-cash-flows/p1' }).flush(null, noContent);

    api.upcoming().subscribe();
    const plain = http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming');
    expect(plain.request.params.keys()).toEqual([]);
    plain.flush([]);

    api.upcoming({ from: '2026-12-01', to: '2026-12-31' }).subscribe();
    const ranged = http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming');
    expect(ranged.request.params.get('from')).toBe('2026-12-01');
    expect(ranged.request.params.get('to')).toBe('2026-12-31');
    ranged.flush([]);
  });

  it('BudgetsApi sends the month, upserts with PUT and deletes by id', () => {
    const api = TestBed.inject(BudgetsApi);
    api.usage('2026-11').subscribe();
    const usage = http.expectOne((r) => r.url === '/api/budgets/usage');
    expect(usage.request.params.get('month')).toBe('2026-11');
    usage.flush({ month: '2026-11', totalBudget: 0, totalSpent: 0, items: [] });

    api.list('2026-11').subscribe();
    http.expectOne((r) => r.url === '/api/budgets').flush([]);

    const body = { categoryId: 'c1', month: '2026-11', amount: 5000.25 };
    api.set(body).subscribe();
    const put = http.expectOne({ method: 'PUT', url: '/api/budgets' });
    expect(put.request.body).toEqual(body);
    put.flush({});

    api.delete('b1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/budgets/b1' }).flush(null, noContent);
  });

  it('CounterpartiesApi filters by kind only when given', () => {
    const api = TestBed.inject(CounterpartiesApi);
    api.list().subscribe();
    const all = http.expectOne((r) => r.url === '/api/counterparties');
    expect(all.request.params.keys()).toEqual([]);
    all.flush([]);

    api.list('Supplier').subscribe();
    const suppliers = http.expectOne((r) => r.url === '/api/counterparties');
    expect(suppliers.request.params.get('kind')).toBe('Supplier');
    suppliers.flush([]);

    const body = { name: 'Acme', kind: 'Customer' as const, taxNumber: null };
    api.create(body).subscribe();
    const post = http.expectOne({ method: 'POST', url: '/api/counterparties' });
    expect(post.request.body).toEqual(body);
    post.flush({});

    api.delete('k1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/counterparties/k1' }).flush(null, noContent);
  });

  it('InvoicesApi sends only the filled query parts, pays with a date body and deletes', () => {
    const api = TestBed.inject(InvoicesApi);
    api.list({ counterpartyId: 'k1', status: 'overdue', page: 2, pageSize: 25 }).subscribe();
    const list = http.expectOne((r) => r.url === '/api/invoices');
    expect(list.request.params.keys().sort()).toEqual(['counterpartyId', 'page', 'pageSize', 'status']);
    expect(list.request.params.get('status')).toBe('overdue');
    list.flush({ items: [], page: 2, pageSize: 25, totalCount: 0 });

    api.list().subscribe();
    const bare = http.expectOne((r) => r.url === '/api/invoices');
    expect(bare.request.params.keys()).toEqual([]);
    bare.flush({ items: [], page: 1, pageSize: 25, totalCount: 0 });

    api
      .create({
        counterpartyId: 'k1',
        number: 'F-1',
        amount: 100,
        currency: 'USD',
        issueDate: '2026-11-01',
        dueDate: '2026-12-01',
      })
      .subscribe();
    http.expectOne({ method: 'POST', url: '/api/invoices' }).flush({});

    api.pay('i1', '2026-11-27').subscribe();
    const pay = http.expectOne({ method: 'POST', url: '/api/invoices/i1/pay' });
    expect(pay.request.body).toEqual({ paidDate: '2026-11-27' });
    pay.flush({});

    api.delete('i1').subscribe();
    http.expectOne({ method: 'DELETE', url: '/api/invoices/i1' }).flush(null, noContent);
  });
});
