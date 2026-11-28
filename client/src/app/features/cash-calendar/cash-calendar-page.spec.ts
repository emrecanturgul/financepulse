import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { CashCalendarPage } from './cash-calendar-page';

const flow = {
  id: 'p1',
  categoryId: 'c-out',
  categoryName: 'Kira',
  type: 'Expense',
  description: 'Ofis kirası',
  amount: 25000,
  currency: 'TRY',
  frequency: 'Monthly',
  startDate: '2026-12-01',
  endDate: null,
};
const upcomingItem = (date: string, over: object = {}) => ({
  plannedCashFlowId: 'p1',
  date,
  description: 'Ofis kirası',
  categoryName: 'Kira',
  type: 'Expense',
  amount: 25000,
  currency: 'TRY',
  ...over,
});
const categories = [
  { id: 'c-in', name: 'Satış', type: 'Income' },
  { id: 'c-out', name: 'Kira', type: 'Expense' },
];

describe('CashCalendarPage', () => {
  let http: HttpTestingController;

  function create(manager: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { isManager: signal(manager) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CashCalendarPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  const flushAll = (flows: object[] = [flow], upcoming: object[] = [upcomingItem('2026-12-01')]) => {
    http.expectOne('/api/categories').flush(categories);
    http.expectOne({ method: 'GET', url: '/api/planned-cash-flows' }).flush(flows);
    http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming').flush(upcoming);
  };
  const button = (root: HTMLElement, text: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === text) as HTMLButtonElement | undefined;

  afterEach(() => http.verify());

  it('renders the planned list and the upcoming items grouped by week with tr-TR formatting', () => {
    const { fixture, root } = create(false);
    flushAll(
      [flow],
      [upcomingItem('2026-12-01'), upcomingItem('2026-12-03', { type: 'Income', amount: 1500.5, description: 'Satış' })],
    );
    fixture.detectChanges();

    expect(root.querySelectorAll('.week-title').length).toBe(1);
    const text = root.textContent!.replace(/\s/g, '');
    expect(text).toContain('Aylık');
    expect(text).toContain('₺25.000,00');
    expect(text).toContain('₺1.500,50');
    expect(text).toContain('01.12.2026');
    // A viewer sees no write controls.
    expect(button(root, 'Yeni planlı kalem')).toBeUndefined();
    expect(button(root, 'Sil')).toBeUndefined();
  });

  it('shows empty states per widget', () => {
    const { fixture, root } = create(true);
    flushAll([], []);
    fixture.detectChanges();
    expect(root.textContent).toContain('Henüz planlı kalem yok');
    expect(root.textContent).toContain('planlı ödeme veya tahsilat yok');
  });

  it('retries only the widget that failed', () => {
    const { fixture, root } = create(true);
    http.expectOne('/api/categories').flush(categories);
    http.expectOne({ method: 'GET', url: '/api/planned-cash-flows' }).flush([flow]);
    http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming').flush(null, { status: 500, statusText: 'x' });
    fixture.detectChanges();

    expect(root.textContent).toContain('Yaklaşan kalemler şu anda alınamadı');
    expect(root.textContent).toContain('Ofis kirası');
    button(root, 'Tekrar dene')!.click();
    http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming').flush([]);
  });

  it('deletes only after an in-page confirmation, then reloads both lists', () => {
    const { fixture, root } = create(true);
    flushAll();
    fixture.detectChanges();

    button(root, 'Sil')!.click();
    fixture.detectChanges();
    http.expectNone({ method: 'DELETE', url: '/api/planned-cash-flows/p1' });
    expect(root.textContent).toContain('Silinsin mi?');

    button(root, 'Evet, sil')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/planned-cash-flows/p1' }).flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: '/api/planned-cash-flows' }).flush([]);
    http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming').flush([]);
    fixture.detectChanges();
    expect(root.querySelector('.notice')!.textContent).toContain('silindi');
  });

  it('creates an item: one-off items omit the end date, repeating ones send it', () => {
    const { fixture, root } = create(true);
    flushAll([], []);
    button(root, 'Yeni planlı kalem')!.click();
    fixture.detectChanges();

    const set = (selector: string, value: string) => {
      const el = root.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
      el.value = value;
      el.dispatchEvent(new Event(el instanceof HTMLSelectElement ? 'change' : 'input'));
    };
    set('#pf-category', 'c-out');
    set('#pf-description', 'Kira');
    set('#pf-amount', '25000');
    expect(root.querySelector('#pf-end')).toBeNull();

    set('#pf-frequency', 'Monthly');
    fixture.detectChanges();
    expect(root.querySelector('#pf-end')).not.toBeNull();
    set('#pf-start', '2026-12-01');
    set('#pf-end', '2027-06-01');

    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    const post = http.expectOne({ method: 'POST', url: '/api/planned-cash-flows' });
    expect(post.request.body).toEqual({
      categoryId: 'c-out',
      description: 'Kira',
      amount: 25000,
      currency: 'TRY',
      frequency: 'Monthly',
      startDate: '2026-12-01',
      endDate: '2027-06-01',
    });
    post.flush({ ...flow });
    http.expectOne({ method: 'GET', url: '/api/planned-cash-flows' }).flush([flow]);
    http.expectOne((r) => r.url === '/api/planned-cash-flows/upcoming').flush([]);
  });

  it('blocks an end date before the start date', () => {
    const { fixture, root } = create(true);
    flushAll([], []);
    button(root, 'Yeni planlı kalem')!.click();
    fixture.detectChanges();

    const set = (selector: string, value: string, event = 'input') => {
      const el = root.querySelector(selector) as HTMLInputElement;
      el.value = value;
      el.dispatchEvent(new Event(event));
    };
    set('#pf-category', 'c-out', 'change');
    set('#pf-description', 'Kira');
    set('#pf-amount', '10');
    set('#pf-frequency', 'Weekly', 'change');
    fixture.detectChanges();
    set('#pf-start', '2026-12-10');
    set('#pf-end', '2026-12-01');
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    http.expectNone({ method: 'POST', url: '/api/planned-cash-flows' });
    expect(root.textContent).toContain('Bitiş tarihi başlangıç tarihinden önce olamaz');
  });
});
