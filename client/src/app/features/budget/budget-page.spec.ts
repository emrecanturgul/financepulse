import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { FakeRealtime } from '../../core/realtime/realtime.testing';
import { BudgetPage } from './budget-page';
import { currentMonth, shiftMonth } from './budget.logic';

const categories = [
  { id: 'c-in', name: 'Satış', type: 'Income' },
  { id: 'c-out', name: 'Kira', type: 'Expense' },
  { id: 'c-ops', name: 'Ulaşım', type: 'Expense' },
];
const usage = (month: string) => ({
  month,
  totalBudget: 30000,
  totalSpent: 33000,
  items: [
    { budgetId: 'b1', categoryId: 'c-out', categoryName: 'Kira', budget: 20000, spent: 23000, remaining: -3000, usage: 1.15 },
    { budgetId: 'b2', categoryId: 'c-ops', categoryName: 'Ulaşım', budget: 10000, spent: 5000, remaining: 5000, usage: 0.5 },
  ],
});

describe('BudgetPage', () => {
  let http: HttpTestingController;
  let realtime: FakeRealtime;
  const month = currentMonth();

  function create(manager: boolean) {
    realtime = new FakeRealtime();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { isManager: signal(manager) } },
        { provide: RealtimeService, useValue: realtime },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(BudgetPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  const usageRequest = (m = month) => http.expectOne((r) => r.url === '/api/budgets/usage' && r.params.get('month') === m);
  const button = (root: HTMLElement, text: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === text) as HTMLButtonElement | undefined;

  afterEach(() => http.verify());

  it('requests the current month and marks the over-budget category with a word, not just colour', () => {
    const { fixture, root } = create(false);
    http.expectOne('/api/categories').flush(categories);
    usageRequest().flush(usage(month));
    fixture.detectChanges();

    const rows = root.querySelectorAll('.usage-list li');
    expect(rows.length).toBe(2);
    expect(rows[0].querySelector('.badge-danger')!.textContent).toContain('Aşıldı');
    expect(rows[0].querySelector('.fill.over')).not.toBeNull();
    expect((rows[0].querySelector('.fill') as HTMLElement).style.width).toBe('100%');
    expect(rows[0].textContent).toContain('aşıldı');
    expect(rows[1].querySelector('.badge-ok')!.textContent).toContain('Normal');
    expect((rows[1].querySelector('.fill') as HTMLElement).style.width).toBe('50%');
    expect(root.textContent!.replace(/\s/g, '')).toContain('₺33.000,00');
    // Viewers get no forms or buttons.
    expect(root.querySelector('form')).toBeNull();
    expect(button(root, 'Sil')).toBeUndefined();
  });

  it('moves between months and reloads', () => {
    const { fixture, root } = create(false);
    http.expectOne('/api/categories').flush(categories);
    usageRequest().flush(usage(month));
    fixture.detectChanges();

    (root.querySelector('[aria-label="Önceki ay"]') as HTMLButtonElement).click();
    usageRequest(shiftMonth(month, -1)).flush({ month: shiftMonth(month, -1), totalBudget: 0, totalSpent: 0, items: [] });
    fixture.detectChanges();
    expect(root.textContent).toContain('Bu ay için bütçe tanımlanmamış');
  });

  it('upserts with the chosen month, offering only expense categories', () => {
    const { fixture, root } = create(true);
    http.expectOne('/api/categories').flush(categories);
    usageRequest().flush({ month, totalBudget: 0, totalSpent: 0, items: [] });
    fixture.detectChanges();

    const options = Array.from(root.querySelectorAll('#budget-category option')).map((o) => o.textContent!.trim());
    expect(options).toEqual(['Seçin', 'Kira', 'Ulaşım']);

    const select = root.querySelector('#budget-category') as HTMLSelectElement;
    select.value = 'c-out';
    select.dispatchEvent(new Event('change'));
    const amount = root.querySelector('#budget-amount') as HTMLInputElement;
    amount.value = '20000.5';
    amount.dispatchEvent(new Event('input'));
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));

    const put = http.expectOne({ method: 'PUT', url: '/api/budgets' });
    expect(put.request.body).toEqual({ categoryId: 'c-out', month, amount: 20000.5 });
    put.flush({});
    usageRequest().flush(usage(month));
    fixture.detectChanges();
    expect(root.querySelector('.notice')!.textContent).toContain('kaydedildi');
  });

  it('edits an existing budget by prefilling and locking the category', () => {
    const { fixture, root } = create(true);
    http.expectOne('/api/categories').flush(categories);
    usageRequest().flush(usage(month));
    fixture.detectChanges();

    button(root, 'Düzenle')!.click();
    fixture.detectChanges();
    expect((root.querySelector('#budget-category') as HTMLSelectElement).disabled).toBe(true);
    expect((root.querySelector('#budget-amount') as HTMLInputElement).value).toBe('20000');
  });

  it('deletes by budget id only after confirmation', () => {
    const { fixture, root } = create(true);
    http.expectOne('/api/categories').flush(categories);
    usageRequest().flush(usage(month));
    fixture.detectChanges();

    button(root, 'Sil')!.click();
    fixture.detectChanges();
    http.expectNone({ method: 'DELETE', url: '/api/budgets/b1' });
    button(root, 'Evet, sil')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/budgets/b1' }).flush(null, { status: 204, statusText: 'No Content' });
    usageRequest().flush({ month, totalBudget: 0, totalSpent: 0, items: [] });
  });

  it('shows a retry when the usage call fails', () => {
    const { fixture, root } = create(false);
    http.expectOne('/api/categories').flush(categories);
    usageRequest().flush(null, { status: 500, statusText: 'x' });
    fixture.detectChanges();
    expect(root.querySelector('[role="alert"]')!.textContent).toContain('alınamadı');
    button(root, 'Tekrar dene')!.click();
    usageRequest().flush(usage(month));
  });

  describe('live updates', () => {
    const crossed = (m: string) => ({
      publishedAt: new Date().toISOString(),
      budgetId: 'b1',
      categoryId: 'c-out',
      categoryName: 'Kira',
      month: m,
      threshold: 100 as const,
      budget: 20000,
      spent: 23000,
      usage: 1.15,
    });

    function loaded() {
      const view = create(false);
      http.expectOne('/api/categories').flush(categories);
      usageRequest().flush(usage(month));
      view.fixture.detectChanges();
      return view;
    }

    it('refetches usage quietly when the alert is for the month on screen', () => {
      const { fixture, root } = loaded();
      realtime.budget.next(crossed(month));
      // The old numbers stay visible while the request runs.
      fixture.detectChanges();
      expect(root.querySelectorAll('.usage-list li')).toHaveLength(2);

      usageRequest().flush({ ...usage(month), totalSpent: 41000 });
      fixture.detectChanges();
      expect(root.textContent!.replace(/\s/g, '')).toContain('₺41.000,00');
    });

    it('ignores an alert for another month', () => {
      loaded();
      realtime.budget.next(crossed(shiftMonth(month, -1)));
      http.expectNone((r) => r.url === '/api/budgets/usage');
    });

    it('refetches once after a reconnect', () => {
      loaded();
      realtime.reconnect.next();
      usageRequest().flush(usage(month));
    });

    it('keeps showing the numbers when a quiet refetch fails', () => {
      const { fixture, root } = loaded();
      realtime.budget.next(crossed(month));
      usageRequest().flush(null, { status: 500, statusText: 'Server Error' });
      fixture.detectChanges();
      expect(root.querySelectorAll('.usage-list li')).toHaveLength(2);
      expect(root.querySelector('[role="alert"]')).toBeNull();
    });
  });
});
