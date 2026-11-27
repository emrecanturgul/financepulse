import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Transaction } from '../../core/api/transactions-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { TransactionsPage } from './transactions-page';

const categories = [
  { id: 'c-in', name: 'Satış', type: 'Income' },
  { id: 'c-out', name: 'Kira', type: 'Expense' },
];

const tx = (id: string, over: Partial<Transaction> = {}): Transaction => ({
  id,
  date: '2026-11-20',
  categoryId: 'c-out',
  categoryName: 'Kira',
  type: 'Expense',
  amount: 1500,
  currency: 'TRY',
  amountTry: 1500,
  exchangeRateUsed: null,
  description: 'Ofis kirası',
  ...over,
});

const page = (items: Transaction[], totalCount = items.length, pageNo = 1, pageSize = 50) => ({
  items,
  page: pageNo,
  pageSize,
  totalCount,
});

describe('TransactionsPage', () => {
  let http: HttpTestingController;
  let router: Router;

  async function create(opts: { manager: boolean; url?: string }) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { isManager: signal(opts.manager) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    await router.navigateByUrl(opts.url ?? '/');
    const fixture = TestBed.createComponent(TransactionsPage);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    return { fixture, root };
  }

  const list = (): TestRequest => http.expectOne((r) => r.url === '/api/transactions');
  const flushCategories = () => http.expectOne('/api/categories').flush(categories);
  const buttonByText = (root: HTMLElement, text: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === text) as HTMLButtonElement | undefined;

  afterEach(() => http.verify());

  it('requests the default query and renders rows with colour-coded types and tr-TR money', async () => {
    const { fixture, root } = await create({ manager: false });
    flushCategories();
    const req = list();
    expect(req.request.params.get('sort')).toBe('-date');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('50');
    req.flush(
      page([
        tx('1'),
        tx('2', { type: 'Income', categoryName: 'Satış', amount: 100, currency: 'USD', amountTry: 4250.5, exchangeRateUsed: 42.505 }),
      ]),
    );
    fixture.detectChanges();

    const rows = root.querySelectorAll('tbody tr');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('20.11.2026');
    expect(rows[0].querySelector('.badge.expense')!.textContent!.trim()).toBe('Gider');
    expect(rows[1].querySelector('.badge.income')!.textContent!.trim()).toBe('Gelir');
    const squashed = rows[1].textContent!.replace(/\s/g, '');
    expect(squashed).toContain('$100,00');
    expect(squashed).toContain('₺4.250,50');
    expect(squashed).toContain('Kur:42,5050');
    expect(root.querySelector('.pager')!.textContent).toContain('1–2 / 2 işlem');
  });

  it('reads filters, sort and paging from the URL into the API request', async () => {
    const { fixture, root } = await create({
      manager: false,
      url: '/?from=2026-01-01&to=2026-02-01&type=Income&currency=EUR&categoryId=c-in&search=kira&sort=amount&page=2&pageSize=25',
    });
    flushCategories();
    const req = list();
    const p = req.request.params;
    expect([p.get('from'), p.get('to'), p.get('type'), p.get('currency'), p.get('categoryId'), p.get('search')]).toEqual([
      '2026-01-01',
      '2026-02-01',
      'Income',
      'EUR',
      'c-in',
      'kira',
    ]);
    expect([p.get('sort'), p.get('page'), p.get('pageSize')]).toEqual(['amount', '2', '25']);
    req.flush(page([tx('1')], 60, 2, 25));
    fixture.detectChanges();
    expect((root.querySelector('#f-search') as HTMLInputElement).value).toBe('kira');
    expect((root.querySelector('#f-currency') as HTMLSelectElement).value).toBe('EUR');
    expect(root.querySelector('.pager')!.textContent).toContain('26–26 / 60 işlem');
    expect(root.querySelector('.pager')!.textContent).toContain('Sayfa 2 / 3');
  });

  it('sorts by clicking the column header and writes it to the URL', async () => {
    const { fixture, root } = await create({ manager: false });
    flushCategories();
    list().flush(page([tx('1')]));
    fixture.detectChanges();

    buttonByText(root, 'Tutar ↕')!.click();
    await fixture.whenStable();
    expect(router.url).toBe('/?sort=-amount');
    fixture.detectChanges();
    const req = list();
    expect(req.request.params.get('sort')).toBe('-amount');
    req.flush(page([tx('1')]));
    fixture.detectChanges();
    expect(root.querySelector('th[aria-sort="descending"]')!.textContent).toContain('Tutar');
  });

  it('goes to the next page and keeps the page size choice', async () => {
    const { fixture, root } = await create({ manager: false, url: '/?pageSize=25' });
    flushCategories();
    list().flush(page(Array.from({ length: 25 }, (_, i) => tx(String(i))), 60, 1, 25));
    fixture.detectChanges();
    expect((buttonByText(root, 'Önceki') as HTMLButtonElement).disabled).toBe(true);

    buttonByText(root, 'Sonraki')!.click();
    await fixture.whenStable();
    expect(router.url).toBe('/?page=2&pageSize=25');
    fixture.detectChanges();
    list().flush(page([tx('x')], 60, 2, 25));
  });

  it('applies a text filter after the debounce and resets to page 1', async () => {
    const { fixture, root } = await create({ manager: false, url: '/?page=2' });
    flushCategories();
    list().flush(page([tx('1')], 80, 2, 50));
    fixture.detectChanges();

    const input = root.querySelector('#f-search') as HTMLInputElement;
    input.value = ' ofis ';
    input.dispatchEvent(new Event('input'));
    await new Promise((resolve) => setTimeout(resolve, 400));
    await fixture.whenStable();
    expect(router.url).toBe('/?search=ofis');
    fixture.detectChanges();
    list().flush(page([]));
  });

  it('does not navigate when the date range is reversed', async () => {
    const { fixture, root } = await create({ manager: false });
    flushCategories();
    list().flush(page([tx('1')]));
    fixture.detectChanges();

    for (const [id, value] of [['#f-from', '2026-05-01'], ['#f-to', '2026-04-01']]) {
      const el = root.querySelector(id) as HTMLInputElement;
      el.value = value;
      el.dispatchEvent(new Event('input'));
    }
    await new Promise((resolve) => setTimeout(resolve, 400));
    fixture.detectChanges();
    expect(router.url).toBe('/');
    expect(root.textContent).toContain('Başlangıç tarihi bitiş tarihinden sonra olamaz.');
  });

  it('shows the empty state, with a different text when filters are active', async () => {
    const { fixture, root } = await create({ manager: false });
    flushCategories();
    list().flush(page([]));
    fixture.detectChanges();
    expect(root.textContent).toContain('Henüz işlem yok.');
  });

  it('shows the filtered-empty text and a clear button', async () => {
    const { fixture, root } = await create({ manager: false, url: '/?type=Income' });
    flushCategories();
    list().flush(page([]));
    fixture.detectChanges();
    expect(root.textContent).toContain('Bu filtrelere uyan işlem yok.');
    expect(buttonByText(root, 'Filtreleri temizle')).toBeDefined();
  });

  it('shows an error with a working retry', async () => {
    const { fixture, root } = await create({ manager: false });
    flushCategories();
    list().flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(root.querySelector('[role="alert"]')!.textContent).toContain('İşlemler şu anda alınamadı.');
    buttonByText(root, 'Tekrar dene')!.click();
    list().flush(page([tx('1')]));
    fixture.detectChanges();
    expect(root.querySelectorAll('tbody tr').length).toBe(1);
  });

  it('shows the server explanation for a 400 on the list', async () => {
    const { fixture, root } = await create({ manager: false, url: '/?from=2026-01-01' });
    flushCategories();
    list().flush({ title: 'x', detail: 'Tarih aralığı geçersiz.' }, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();
    expect(root.textContent).toContain('Tarih aralığı geçersiz.');
  });

  it('jumps to the last page when the current one no longer exists', async () => {
    const { fixture } = await create({ manager: false, url: '/?page=3' });
    flushCategories();
    list().flush(page([], 60, 3, 50));
    await fixture.whenStable();
    expect(router.url).toBe('/?page=2');
    fixture.detectChanges();
    list().flush(page([tx('1')], 60, 2, 50));
  });

  describe('roles', () => {
    it('Manager sees "Yeni işlem" and a delete action on each row', async () => {
      const { fixture, root } = await create({ manager: true });
      flushCategories();
      list().flush(page([tx('1'), tx('2')]));
      fixture.detectChanges();
      expect(buttonByText(root, 'Yeni işlem')).toBeDefined();
      expect(root.querySelectorAll('tbody button').length).toBe(2);
    });

    it('Viewer sees no write actions', async () => {
      const { fixture, root } = await create({ manager: false });
      flushCategories();
      list().flush(page([tx('1')]));
      fixture.detectChanges();
      expect(buttonByText(root, 'Yeni işlem')).toBeUndefined();
      expect(root.querySelectorAll('tbody button').length).toBe(0);
    });
  });

  describe('delete', () => {
    it('asks in the page first, then deletes and reloads', async () => {
      const { fixture, root } = await create({ manager: true });
      flushCategories();
      list().flush(page([tx('1'), tx('2')]));
      fixture.detectChanges();

      (root.querySelector('tbody button') as HTMLButtonElement).click();
      fixture.detectChanges();
      expect(root.textContent).toContain('Silinsin mi?');
      http.expectNone('/api/transactions/1');

      buttonByText(root, 'Evet, sil')!.click();
      http.expectOne({ method: 'DELETE', url: '/api/transactions/1' }).flush(null, { status: 204, statusText: 'No Content' });
      fixture.detectChanges();
      list().flush(page([tx('2')]));
      fixture.detectChanges();
      expect(root.textContent).toContain('İşlem silindi.');
      expect(root.querySelectorAll('tbody tr').length).toBe(1);
    });

    it('cancelling the confirmation sends nothing', async () => {
      const { fixture, root } = await create({ manager: true });
      flushCategories();
      list().flush(page([tx('1')]));
      fixture.detectChanges();
      (root.querySelector('tbody button') as HTMLButtonElement).click();
      fixture.detectChanges();
      buttonByText(root, 'Vazgeç')!.click();
      fixture.detectChanges();
      expect(root.textContent).not.toContain('Silinsin mi?');
    });

    it('shows the server message when the delete fails', async () => {
      const { fixture, root } = await create({ manager: true });
      flushCategories();
      list().flush(page([tx('1')]));
      fixture.detectChanges();
      (root.querySelector('tbody button') as HTMLButtonElement).click();
      fixture.detectChanges();
      buttonByText(root, 'Evet, sil')!.click();
      http
        .expectOne({ method: 'DELETE', url: '/api/transactions/1' })
        .flush({ title: 'Bulunamadı', detail: 'İşlem bulunamadı.' }, { status: 404, statusText: 'Not Found' });
      fixture.detectChanges();
      expect(root.querySelector('.alert')!.textContent).toContain('İşlem bulunamadı.');
    });
  });

  it('opens the new-transaction form for a Manager and reloads after saving', async () => {
    const { fixture, root } = await create({ manager: true });
    flushCategories();
    list().flush(page([]));
    fixture.detectChanges();

    buttonByText(root, 'Yeni işlem')!.click();
    fixture.detectChanges();
    expect(root.querySelector('app-transaction-form')).not.toBeNull();

    const form = root.querySelector('app-transaction-form')!;
    const set = (selector: string, value: string, event = 'input') => {
      const el = form.querySelector(selector) as HTMLInputElement;
      el.value = value;
      el.dispatchEvent(new Event(event));
    };
    set('#tx-category', 'c-in', 'change');
    set('#tx-amount', '75.5');
    (form.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    http.expectOne({ method: 'POST', url: '/api/transactions' }).flush({});
    fixture.detectChanges();
    list().flush(page([tx('1')]));
    fixture.detectChanges();
    expect(root.querySelector('app-transaction-form')).toBeNull();
    expect(root.textContent).toContain('İşlem eklendi.');
  });
});
