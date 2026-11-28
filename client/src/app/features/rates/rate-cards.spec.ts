import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { FakeRealtime } from '../../core/realtime/realtime.testing';
import { ExchangeRate } from '../../core/api/rates-api.service';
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
  let realtime: FakeRealtime;

  function create() {
    realtime = new FakeRealtime();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: RealtimeService, useValue: realtime }],
    });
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

  const current = () => http.expectOne('/api/exchange-rates/current');

  afterEach(() => http.verify());

  it('shows both currencies with change and source line', () => {
    const fixture = create();
    current().flush(['USD', 'EUR'].map((c) => body(c, '2026-11-24', 42.5)));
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
    current().flush(['USD', 'EUR'].map((c) => body(c, '2026-11-24', 42.5, 'Simülasyon')));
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
    current().flush([]);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Henüz kur verisi yok');
  });

  it('shows an error with a working retry button', () => {
    const fixture = create();
    current().flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('[role="alert"]')).not.toBeNull();

    (element.querySelector('button') as HTMLButtonElement).click();
    current().flush([]);
    fixture.detectChanges();
    expect(element.textContent).toContain('Henüz kur verisi yok');
  });

  describe('live updates', () => {
    const stamp = () => new Date().toISOString();
    // The message carries typed rates; the shared helper returns plain strings.
    const rate = (currency: string, date: string, selling: number) => body(currency, date, selling) as ExchangeRate;

    function loaded() {
      const fixture = create();
      current().flush(['USD', 'EUR'].map((c) => body(c, '2026-11-24', 42.5)));
      for (const currency of ['USD', 'EUR']) {
        onOrBefore(currency, '2026-11-23').flush(body(currency, '2026-11-21', 42.0));
      }
      fixture.detectChanges();
      return { fixture, root: fixture.nativeElement as HTMLElement };
    }

    it('updates the values and the change in place without any request', () => {
      const { fixture, root } = loaded();
      realtime.rates.next({ publishedAt: stamp(), rates: [rate('USD', '2026-11-24', 42.9), rate('EUR', '2026-11-24', 41.5)] });
      fixture.detectChanges();

      const text = root.textContent!;
      expect(text).toContain('42,9000');
      expect(text).toContain('41,5000');
      // The change is still measured against the previous published day (42.0).
      expect(text).toContain('Yükseldi');
      expect(text).toContain('Düştü');
      http.expectNone(() => true);
    });

    it('moves a card to the new publish day and uses the old day as the previous one', () => {
      const { fixture, root } = loaded();
      realtime.rates.next({ publishedAt: stamp(), rates: [rate('USD', '2026-11-25', 43.0)] });
      fixture.detectChanges();
      expect(root.textContent).toContain('25 Kasım 2026');
      expect(root.textContent).toContain('43,0000');
    });

    it('ignores a currency it does not show and an older day', () => {
      const { fixture, root } = loaded();
      realtime.rates.next({ publishedAt: stamp(), rates: [rate('GBP', '2026-11-24', 50), rate('USD', '2026-11-20', 10)] });
      fixture.detectChanges();
      expect(root.textContent).toContain('42,5000');
      expect(root.textContent).not.toContain('10,0000');
    });

    it('fetches instead when it has nothing to update yet', () => {
      const fixture = create();
      current().flush([]);
      fixture.detectChanges();
      realtime.rates.next({ publishedAt: stamp(), rates: [rate('USD', '2026-11-24', 42.5)] });
      current().flush([body('USD', '2026-11-24', 42.5)]);
      onOrBefore('USD').flush(null, notFound);
      fixture.detectChanges();
      expect((fixture.nativeElement as HTMLElement).textContent).toContain('42,5000');
    });

    it('refetches quietly once after a reconnect', () => {
      const { fixture, root } = loaded();
      realtime.reconnect.next();
      fixture.detectChanges();
      expect(root.textContent).toContain('42,5000'); // still shown, no skeleton
      current().flush(['USD', 'EUR'].map((c) => body(c, '2026-11-24', 43.3)));
      for (const currency of ['USD', 'EUR']) {
        onOrBefore(currency, '2026-11-23').flush(body(currency, '2026-11-21', 42.0));
      }
      fixture.detectChanges();
      expect(root.textContent).toContain('43,3000');
    });
  });
});
