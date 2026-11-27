import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ExchangeRate, RatesApi, addDays } from './rates-api.service';

const usd: ExchangeRate = { currency: 'USD', date: '2026-11-24', buyingRate: 42.1, sellingRate: 42.2, source: 'TCMB EVDS' };
const onOrBeforeUrl = (r: { url: string }) => r.url === '/api/exchange-rates/on-or-before';

describe('RatesApi', () => {
  let api: RatesApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(RatesApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks on-or-before with currency and ISO date', () => {
    let result: ExchangeRate | null | undefined;
    api.onOrBefore('USD', '2026-11-25').subscribe((r) => (result = r));
    const req = http.expectOne(onOrBeforeUrl);
    expect(req.request.params.get('currency')).toBe('USD');
    expect(req.request.params.get('date')).toBe('2026-11-25');
    req.flush(usd);
    expect(result).toEqual(usd);
  });

  it('maps 404 to null', () => {
    let result: ExchangeRate | null | undefined;
    api.onOrBefore('EUR', '2026-11-25').subscribe((r) => (result = r));
    http.expectOne(onOrBeforeUrl).flush(null, { status: 404, statusText: 'Not Found' });
    expect(result).toBeNull();
  });

  it('rethrows other errors', () => {
    let status: number | undefined;
    api.onOrBefore('EUR', '2026-11-25').subscribe({ error: (e) => (status = e.status) });
    http.expectOne(onOrBeforeUrl).flush(null, { status: 500, statusText: 'Server Error' });
    expect(status).toBe(500);
  });

  it('current reads all latest rates in one call', () => {
    let result: ExchangeRate[] = [];
    api.current().subscribe((r) => (result = r));
    http.expectOne('/api/exchange-rates/current').flush([usd]);
    expect(result).toEqual([usd]);
  });

  it('history sends the range and returns the list', () => {
    let result: ExchangeRate[] = [];
    api.history('USD', '2025-11-25', '2026-11-25').subscribe((r) => (result = r));
    const req = http.expectOne((r) => r.url === '/api/exchange-rates');
    expect(req.request.params.get('from')).toBe('2025-11-25');
    expect(req.request.params.get('to')).toBe('2026-11-25');
    req.flush([usd]);
    expect(result).toEqual([usd]);
  });

  it('adds days across month ends', () => {
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
  });
});
