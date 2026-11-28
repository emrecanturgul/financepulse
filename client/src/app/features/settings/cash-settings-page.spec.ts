import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AuthService } from '../../core/auth/auth.service';
import { CashSettingsPage } from './cash-settings-page';

const URL = '/api/companies/me/cash-position';

describe('CashSettingsPage', () => {
  let http: HttpTestingController;

  function create(manager: boolean) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isManager: signal(manager) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CashSettingsPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  afterEach(() => http.verify());

  it('shows the loaded values and lets a manager save them, sending numbers and ISO dates', () => {
    const { fixture, root } = create(true);
    http.expectOne(URL).flush({ openingBalance: -2500.5, openingBalanceDate: '2026-11-01', minimumCashBuffer: 10000 });
    fixture.detectChanges();

    expect((root.querySelector('#cash-balance') as HTMLInputElement).value).toBe('-2500.5');
    expect((root.querySelector('#cash-date') as HTMLInputElement).value).toBe('2026-11-01');

    const buffer = root.querySelector('#cash-buffer') as HTMLInputElement;
    buffer.value = '12000';
    buffer.dispatchEvent(new Event('input'));
    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));

    const put = http.expectOne({ method: 'PUT', url: URL });
    expect(put.request.body).toEqual({ openingBalance: -2500.5, openingBalanceDate: '2026-11-01', minimumCashBuffer: 12000 });
    put.flush({ openingBalance: -2500.5, openingBalanceDate: '2026-11-01', minimumCashBuffer: 12000 });
    fixture.detectChanges();
    expect(root.querySelector('.notice')!.textContent).toContain('kaydedildi');
  });

  it('does not submit while required fields are empty', () => {
    const { fixture, root } = create(true);
    http.expectOne(URL).flush({ openingBalance: null, openingBalanceDate: null, minimumCashBuffer: 0 });
    fixture.detectChanges();

    (root.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    http.expectNone({ method: 'PUT', url: URL });
    expect(root.querySelectorAll('.field-error').length).toBeGreaterThan(0);
  });

  it('is read-only for a viewer', () => {
    const { fixture, root } = create(false);
    http.expectOne(URL).flush({ openingBalance: 100, openingBalanceDate: '2026-11-01', minimumCashBuffer: 0 });
    fixture.detectChanges();

    expect((root.querySelector('#cash-balance') as HTMLInputElement).disabled).toBe(true);
    expect(root.querySelector('button[type="submit"]')).toBeNull();
  });

  it('offers a retry when loading fails', () => {
    const { fixture, root } = create(true);
    http.expectOne(URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(root.querySelector('[role="alert"]')!.textContent).toContain('alınamadı');

    (root.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    http.expectOne(URL).flush({ openingBalance: null, openingBalanceDate: null, minimumCashBuffer: 0 });
  });
});
