import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { CounterpartiesPage } from './counterparties-page';

const rows = [
  { id: 'k1', name: 'Acme', kind: 'Customer', taxNumber: '1234567890', openInvoiceCount: 2, averageDelayDays: 4.5 },
  { id: 'k2', name: 'Tedarik AŞ', kind: 'Supplier', taxNumber: null, openInvoiceCount: 0, averageDelayDays: null },
];

describe('CounterpartiesPage', () => {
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
    const fixture = TestBed.createComponent(CounterpartiesPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  const list = () => http.expectOne((r) => r.url === '/api/counterparties');
  const button = (root: HTMLElement, text: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === text) as HTMLButtonElement | undefined;

  afterEach(() => http.verify());

  it('lists payment behaviour in plain language', () => {
    const { fixture, root } = create(false);
    const req = list();
    expect(req.request.params.keys()).toEqual([]);
    req.flush(rows);
    fixture.detectChanges();

    const text = root.querySelector('tbody')!.textContent!;
    expect(text).toContain('2 açık fatura');
    expect(text).toContain('ortalama 4,5 gün gecikmeli ödüyor');
    expect(text).toContain('henüz ödeme yok');
    expect(button(root, 'Yeni kayıt')).toBeUndefined();
  });

  it('filters by kind through the API', () => {
    const { fixture, root } = create(false);
    list().flush(rows);
    fixture.detectChanges();

    const select = root.querySelector('#cp-filter') as HTMLSelectElement;
    select.value = 'Supplier';
    select.dispatchEvent(new Event('change'));
    const req = list();
    expect(req.request.params.get('kind')).toBe('Supplier');
    req.flush([]);
    fixture.detectChanges();
    expect(root.textContent).toContain('Bu türde kayıt yok');
  });

  it('rejects a malformed tax number locally and sends null when it is empty', () => {
    const { fixture, root } = create(true);
    list().flush([]);
    fixture.detectChanges();
    button(root, 'Yeni kayıt')!.click();
    fixture.detectChanges();

    const type = (selector: string, value: string) => {
      const el = root.querySelector(selector) as HTMLInputElement;
      el.value = value;
      el.dispatchEvent(new Event('input'));
    };
    const submit = () => (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));

    type('#cp-name', 'Yeni Firma');
    type('#cp-tax', '123');
    submit();
    fixture.detectChanges();
    http.expectNone({ method: 'POST', url: '/api/counterparties' });
    expect(root.textContent).toContain('10 (VKN) ya da 11 (TCKN)');

    type('#cp-tax', '');
    submit();
    const post = http.expectOne({ method: 'POST', url: '/api/counterparties' });
    expect(post.request.body).toEqual({ name: 'Yeni Firma', kind: 'Customer', taxNumber: null });
    post.flush({});
    list().flush(rows);
  });

  it('shows the server message when a counterparty with invoices cannot be deleted', () => {
    const { fixture, root } = create(true);
    list().flush(rows);
    fixture.detectChanges();

    button(root, 'Sil')!.click();
    fixture.detectChanges();
    button(root, 'Evet, sil')!.click();
    http
      .expectOne({ method: 'DELETE', url: '/api/counterparties/k1' })
      .flush({ title: 'Çakışma', status: 409, detail: 'Faturası olan kayıt silinemez.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(root.querySelector('.alert')!.textContent).toContain('Faturası olan kayıt silinemez.');
  });
});
