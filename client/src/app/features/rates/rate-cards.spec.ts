import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RateCards } from './rate-cards';

const body = (currency: string, date: string, selling: number, source = 'TCMB EVDS') => ({
  currency,
  date,
  buyingRate: selling - 0.1,
  sellingRate: selling,
  source,
});
const notFound = { status: 404, statusText: 'Not Found' };

describe('RateCards', () => {
  let http: HttpTestingController;

  function create() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(RateCards);
    fixture.detectChanges();
    return fixture;
  }

  const onOrBefore = (currency: string, date?: string) =>
    http.expectOne(
      (r) =>
        r.url === '/api/exchange-rates/on-or-before' &&
        r.params.get('currency') === currency &&
        (date === undefined || r.params.get('date') === date),
    );

  afterEach(() => http.verify());

  it('shows both currencies with change and source line', () => {
    const fixture = create();
    for (const currency of ['USD', 'EUR']) {
      onOrBefore(currency).flush(body(currency, '2026-11-24', 42.5));
    }
    for (const currency of ['USD', 'EUR']) {
      // The previous day is looked up from the day before the latest published date.
      onOrBefore(currency, '2026-11-23').flush(body(currency, '2026-11-21', 42.0));
    }
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent!;
    expect(text).toContain('USD');
    expect(text).toContain('EUR');
    expect(text).toContain('Yükseldi');
    expect(text).toContain('42,5000');
    expect(text).toContain('24 Kasım 2026');
    expect(text).toContain('Kaynak: TCMB EVDS');
  });

  it('shows the simulation line when the source says so', () => {
    const fixture = create();
    for (const currency of ['USD', 'EUR']) {
      onOrBefore(currency).flush(body(currency, '2026-11-24', 42.5, 'Simülasyon'));
    }
    for (const currency of ['USD', 'EUR']) {
      onOrBefore(currency, '2026-11-23').flush(null, notFound);
    }
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent!;
    expect(text).toContain('Kaynak: Simülasyon (gerçek TCMB verisi değil)');
    expect(text).not.toContain('önceki yayın');
  });

  it('shows the empty state when the API has no data', () => {
    const fixture = create();
    for (const currency of ['USD', 'EUR']) {
      onOrBefore(currency).flush(null, notFound);
    }
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Henüz kur verisi yok');
  });

  it('shows an error with a working retry button', () => {
    const fixture = create();
    onOrBefore('USD').flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('[role="alert"]')).not.toBeNull();

    (element.querySelector('button') as HTMLButtonElement).click();
    // The failed first load cancelled its EUR request; only the retry's open requests need answers.
    const open = http.match((r) => r.url === '/api/exchange-rates/on-or-before').filter((r) => !r.cancelled);
    expect(open.length).toBe(2);
    open.forEach((r) => r.flush(null, notFound));
    fixture.detectChanges();
    expect(element.textContent).toContain('Henüz kur verisi yok');
  });
});
