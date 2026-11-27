import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../core/auth/auth.service';
import { CompanyPage } from './company-page';

const company = {
  id: 'k1',
  name: 'Acme Ltd.',
  taxNumber: '1234567890' as string | null,
  baseCurrency: 'TRY',
  createdAt: '2026-11-21T10:00:00Z',
};

describe('CompanyPage', () => {
  let http: HttpTestingController;

  function create(manager: boolean, body = company) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isManager: signal(manager) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CompanyPage);
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: '/api/companies/me' }).flush(body);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const set = (selector: string, value: string) => {
      const el = root.querySelector(selector) as HTMLInputElement;
      el.value = value;
      el.dispatchEvent(new Event('input'));
    };
    const submit = () => {
      (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    };
    return { fixture, root, set, submit };
  }

  afterEach(() => http.verify());

  it('fills the form and shows the read-only facts', () => {
    const { root } = create(true);
    expect((root.querySelector('#company-name') as HTMLInputElement).value).toBe('Acme Ltd.');
    expect((root.querySelector('#company-tax') as HTMLInputElement).value).toBe('1234567890');
    expect(root.textContent).toContain('Ana para birimi: TRY');
    expect(root.textContent).toContain('21 Kasım 2026');
  });

  it('Viewer sees the values read-only with no save button', () => {
    const { root, submit } = create(false);
    expect((root.querySelector('#company-name') as HTMLInputElement).disabled).toBe(true);
    expect((root.querySelector('#company-tax') as HTMLInputElement).disabled).toBe(true);
    expect(root.querySelector('button[type="submit"]')).toBeNull();
    submit();
    http.expectNone('/api/companies/me');
  });

  it('Manager saves trimmed values; empty tax number is sent as null', () => {
    const { fixture, root, set, submit } = create(true);
    set('#company-name', '  Yeni Ad A.Ş. ');
    set('#company-tax', '');
    submit();
    const req = http.expectOne({ method: 'PUT', url: '/api/companies/me' });
    expect(req.request.body).toEqual({ name: 'Yeni Ad A.Ş.', taxNumber: null });
    req.flush({ ...company, name: 'Yeni Ad A.Ş.', taxNumber: null });
    fixture.detectChanges();
    expect(root.textContent).toContain('Şirket bilgileri kaydedildi.');
    expect((root.querySelector('#company-name') as HTMLInputElement).value).toBe('Yeni Ad A.Ş.');
  });

  it('validates the tax number (10 or 11 digits) and the required name', () => {
    const { root, set, submit } = create(true);
    set('#company-name', '');
    set('#company-tax', '12345');
    submit();
    http.expectNone('/api/companies/me');
    const errors = Array.from(root.querySelectorAll('.field-error')).map((e) => e.textContent);
    expect(errors).toEqual(['Bu alan zorunludur.', 'Vergi numarası 10 (VKN) ya da 11 (TCKN) haneli olmalıdır.']);
  });

  it('accepts an 11-digit tax number', () => {
    const { set, submit } = create(true);
    set('#company-tax', '12345678901');
    submit();
    http.expectOne({ method: 'PUT', url: '/api/companies/me' }).flush(company);
  });

  it('maps server field errors (PascalCase) next to the fields', () => {
    const { fixture, root, submit } = create(true);
    submit();
    http.expectOne('/api/companies/me').flush(
      { title: 'Doğrulama hatası', errors: { TaxNumber: ['Vergi numarası geçersiz.'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();
    expect(root.querySelector('.field-error')!.textContent).toBe('Vergi numarası geçersiz.');
    expect(root.querySelector('.alert')).toBeNull();
  });

  it('shows an error with retry when loading fails', () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isManager: signal(true) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CompanyPage);
    fixture.detectChanges();
    http.expectOne('/api/companies/me').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[role="alert"]')!.textContent).toContain('Şirket bilgileri şu anda alınamadı.');
    (root.querySelector('button') as HTMLButtonElement).click();
    http.expectOne('/api/companies/me').flush(company);
  });
});
