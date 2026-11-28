import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Invoice } from '../../core/api/invoices-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { InvoicesPage } from './invoices-page';

const counterparties = [{ id: 'k1', name: 'Acme', kind: 'Customer', taxNumber: null, openInvoiceCount: 1, averageDelayDays: null }];

const invoice = (id: string, over: Partial<Invoice> = {}): Invoice => ({
  id,
  counterpartyId: 'k1',
  counterpartyName: 'Acme',
  kind: 'Customer',
  number: 'F-' + id,
  amount: 1000,
  currency: 'TRY',
  issueDate: '2026-11-01',
  dueDate: '2026-12-01',
  paidDate: null,
  delayDays: null,
  isOverdue: false,
  ...over,
});
const page = (items: Invoice[], totalCount = items.length) => ({ items, page: 1, pageSize: 25, totalCount });

describe('InvoicesPage', () => {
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
    const fixture = TestBed.createComponent(InvoicesPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  const list = () => http.expectOne((r) => r.url === '/api/invoices');
  const flushCounterparties = () => http.expectOne((r) => r.url === '/api/counterparties').flush(counterparties);
  const button = (root: HTMLElement, text: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === text) as HTMLButtonElement | undefined;

  afterEach(() => http.verify());

  it('requests page 1 of 25 and labels each status with a word', () => {
    const { fixture, root } = create(false);
    flushCounterparties();
    const req = list();
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('25');
    req.flush(
      page([
        invoice('1'),
        invoice('2', { isOverdue: true }),
        invoice('3', { paidDate: '2026-12-04', delayDays: 3 }),
      ]),
    );
    fixture.detectChanges();

    const badges = Array.from(root.querySelectorAll('tbody .badge')).map((b) => b.textContent!.trim());
    expect(badges).toEqual(['Açık', 'Gecikmiş', 'Ödendi']);
    expect(root.querySelectorAll('tbody tr')[2].textContent).toContain('3 gün gecikmeli ödendi');
    expect(root.textContent!.replace(/\s/g, '')).toContain('₺1.000,00');
    expect(button(root, 'Yeni fatura')).toBeUndefined();
  });

  it('pages through the list', () => {
    const { fixture, root } = create(false);
    flushCounterparties();
    list().flush(page([invoice('1')], 60));
    fixture.detectChanges();
    expect(root.querySelector('.pager')!.textContent).toContain('Sayfa 1 / 3');

    button(root, 'Sonraki')!.click();
    const next = list();
    expect(next.request.params.get('page')).toBe('2');
    next.flush({ items: [invoice('26')], page: 2, pageSize: 25, totalCount: 60 });
    fixture.detectChanges();
    expect(root.querySelector('.pager')!.textContent).toContain('Sayfa 2 / 3');
  });

  it('filters by status through the API', () => {
    const { fixture, root } = create(false);
    flushCounterparties();
    list().flush(page([invoice('1')]));
    fixture.detectChanges();

    const select = root.querySelector('#inv-status-filter') as HTMLSelectElement;
    select.value = 'overdue';
    select.dispatchEvent(new Event('change'));
    const req = list();
    expect(req.request.params.get('status')).toBe('overdue');
    expect(req.request.params.get('page')).toBe('1');
    req.flush(page([]));
    fixture.detectChanges();
    expect(root.textContent).toContain('Bu filtrelere uyan fatura yok');
  });

  it('marks as paid with an ISO date after the inline form is confirmed', () => {
    const { fixture, root } = create(true);
    flushCounterparties();
    list().flush(page([invoice('1')]));
    fixture.detectChanges();

    button(root, 'Ödendi')!.click();
    fixture.detectChanges();
    const date = root.querySelector('#pay-1') as HTMLInputElement;
    date.value = '2026-11-20';
    date.dispatchEvent(new Event('input'));
    button(root, 'Kaydet')!.click();

    const post = http.expectOne({ method: 'POST', url: '/api/invoices/1/pay' });
    expect(post.request.body).toEqual({ paidDate: '2026-11-20' });
    post.flush(invoice('1', { paidDate: '2026-11-20', delayDays: -11 }));
    list().flush(page([invoice('1', { paidDate: '2026-11-20', delayDays: -11 })]));
    fixture.detectChanges();
    expect(root.querySelector('.notice')!.textContent).toContain('ödendi');
    expect(button(root, 'Ödendi')).toBeUndefined();
  });

  it('rejects a payment date before the issue date without calling the API', () => {
    const { fixture, root } = create(true);
    flushCounterparties();
    list().flush(page([invoice('1')]));
    fixture.detectChanges();

    button(root, 'Ödendi')!.click();
    fixture.detectChanges();
    const date = root.querySelector('#pay-1') as HTMLInputElement;
    date.value = '2026-10-01';
    date.dispatchEvent(new Event('input'));
    button(root, 'Kaydet')!.click();
    fixture.detectChanges();

    http.expectNone({ method: 'POST', url: '/api/invoices/1/pay' });
    expect(root.textContent).toContain('Ödeme tarihi fatura tarihinden önce olamaz');
  });

  it('shows the 409 message and refreshes when the invoice was already paid', () => {
    const { fixture, root } = create(true);
    flushCounterparties();
    list().flush(page([invoice('1')]));
    fixture.detectChanges();

    button(root, 'Ödendi')!.click();
    fixture.detectChanges();
    button(root, 'Kaydet')!.click();
    http
      .expectOne({ method: 'POST', url: '/api/invoices/1/pay' })
      .flush({ title: 'Çakışma', status: 409, detail: 'Fatura zaten ödenmiş.' }, { status: 409, statusText: 'Conflict' });
    list().flush(page([invoice('1', { paidDate: '2026-11-20', delayDays: -1 })]));
    fixture.detectChanges();
    expect(root.querySelector('.alert')!.textContent).toContain('Fatura zaten ödenmiş.');
  });

  it('deletes after an in-page confirmation', () => {
    const { fixture, root } = create(true);
    flushCounterparties();
    list().flush(page([invoice('1')]));
    fixture.detectChanges();

    button(root, 'Sil')!.click();
    fixture.detectChanges();
    http.expectNone({ method: 'DELETE', url: '/api/invoices/1' });
    button(root, 'Evet, sil')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/invoices/1' }).flush(null, { status: 204, statusText: 'No Content' });
    list().flush(page([]));
    fixture.detectChanges();
    expect(root.querySelector('.notice')!.textContent).toContain('silindi');
  });

  it('creates an invoice with plain numbers and ISO dates', () => {
    const { fixture, root } = create(true);
    flushCounterparties();
    list().flush(page([]));
    fixture.detectChanges();
    button(root, 'Yeni fatura')!.click();
    fixture.detectChanges();

    const set = (selector: string, value: string, event = 'input') => {
      const el = root.querySelector(selector) as HTMLInputElement;
      el.value = value;
      el.dispatchEvent(new Event(event));
    };
    set('#inv-counterparty', 'k1', 'change');
    set('#inv-number', ' F-100 ');
    set('#inv-amount', '1250.75');
    set('#inv-currency', 'USD', 'change');
    set('#inv-issue', '2026-11-01');
    set('#inv-due', '2026-12-01');
    (root.querySelector('form.panel') as HTMLFormElement).dispatchEvent(new Event('submit'));

    const post = http.expectOne({ method: 'POST', url: '/api/invoices' });
    expect(post.request.body).toEqual({
      counterpartyId: 'k1',
      number: 'F-100',
      amount: 1250.75,
      currency: 'USD',
      issueDate: '2026-11-01',
      dueDate: '2026-12-01',
    });
    post.flush({});
    list().flush(page([]));
  });
});
