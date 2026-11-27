import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { toIsoDate } from '../../core/api/rates-api.service';
import { Category } from '../../core/api/categories-api.service';
import { TransactionForm } from './transaction-form';

const categories: Category[] = [
  { id: 'c-in', name: 'Satış', type: 'Income' },
  { id: 'c-out', name: 'Kira', type: 'Expense' },
];

describe('TransactionForm', () => {
  let http: HttpTestingController;

  function create() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(TransactionForm);
    fixture.componentRef.setInput('categories', categories);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const set = (selector: string, value: string, event = 'input') => {
      const el = root.querySelector(selector) as HTMLInputElement | HTMLSelectElement;
      el.value = value;
      el.dispatchEvent(new Event(event));
    };
    const submit = () => {
      (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    };
    return { fixture, root, set, submit };
  }

  afterEach(() => http.verify());

  it('defaults to today and TRY, with categories grouped by type', () => {
    const { root } = create();
    expect((root.querySelector('#tx-date') as HTMLInputElement).value).toBe(toIsoDate(new Date()));
    expect((root.querySelector('#tx-currency') as HTMLSelectElement).value).toBe('TRY');
    const groups = Array.from(root.querySelectorAll('optgroup')).map((g) => g.label);
    expect(groups).toEqual(['Gelir', 'Gider']);
  });

  it('shows validation messages and sends nothing when the form is invalid', () => {
    const { root, set, submit, fixture } = create();
    set('#tx-amount', '1.005');
    set('#tx-date', '2999-01-01');
    submit();
    http.expectNone('/api/transactions');
    const text = root.textContent!;
    expect(text).toContain('Bu alan zorunludur.'); // category
    expect(text).toContain('Tutar en fazla 2 ondalık basamak içerebilir.');
    expect(text).toContain('Tarih bugünden sonra olamaz.');
    expect(fixture.componentInstance).toBeTruthy();
  });

  it('rejects zero and negative amounts', () => {
    const { root, set, submit } = create();
    set('#tx-category', 'c-in', 'change');
    set('#tx-amount', '0');
    submit();
    http.expectNone('/api/transactions');
    expect(root.textContent).toContain('Tutar sıfırdan büyük olmalıdır.');
  });

  it('posts the request with a numeric amount and emits created', () => {
    const { fixture, set, submit } = create();
    let created = 0;
    fixture.componentInstance.created.subscribe(() => created++);
    set('#tx-category', 'c-out', 'change');
    set('#tx-date', '2026-11-20');
    set('#tx-amount', '1234.56');
    set('#tx-currency', 'USD', 'change');
    set('#tx-description', '  Kasım kirası ');
    submit();
    const req = http.expectOne({ method: 'POST', url: '/api/transactions' });
    expect(req.request.body).toEqual({
      categoryId: 'c-out',
      date: '2026-11-20',
      amount: 1234.56,
      currency: 'USD',
      description: 'Kasım kirası',
    });
    req.flush({});
    expect(created).toBe(1);
  });

  it('leaves the description out when empty', () => {
    const { set, submit } = create();
    set('#tx-category', 'c-in', 'change');
    set('#tx-amount', '10');
    submit();
    const req = http.expectOne('/api/transactions');
    expect(req.request.body.description).toBeUndefined();
    req.flush({});
  });

  it('maps PascalCase server field errors next to the fields', () => {
    const { root, set, submit, fixture } = create();
    set('#tx-category', 'c-in', 'change');
    set('#tx-amount', '10');
    submit();
    http.expectOne('/api/transactions').flush(
      { title: 'Doğrulama hatası', errors: { Amount: ['Tutar çok büyük.'], Date: ['Tarih geçersiz.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();
    const errors = Array.from(root.querySelectorAll('.field-error')).map((e) => e.textContent);
    expect(errors).toEqual(['Tarih geçersiz.', 'Tutar çok büyük.']);
    expect(root.querySelector('.alert')).toBeNull();
  });

  it('shows the 409 "no rate" message as a form message and keeps the input', () => {
    const { root, set, submit, fixture } = create();
    set('#tx-category', 'c-in', 'change');
    set('#tx-currency', 'EUR', 'change');
    set('#tx-amount', '50');
    submit();
    http.expectOne('/api/transactions').flush(
      { title: 'Kur bulunamadı', status: 409, detail: 'Bu tarih için EUR kuru bulunamadı.' },
      { status: 409, statusText: 'Conflict' },
    );
    fixture.detectChanges();
    expect(root.querySelector('.alert')!.textContent).toContain('Bu tarih için EUR kuru bulunamadı.');
    expect((root.querySelector('#tx-amount') as HTMLInputElement).value).toBe('50');
  });
});
