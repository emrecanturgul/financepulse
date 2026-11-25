import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NgxEchartsDirective } from 'ngx-echarts';
import { RateCards } from './rate-cards';
import { RatesPage } from './rates-page';

// jsdom has no canvas, so the chart directive and the cards are replaced by inert stand-ins.
@Component({ selector: '[echarts]', template: '' })
class FakeChart {
  readonly options = input<unknown>();
}
@Component({ selector: 'app-rate-cards', template: '' })
class FakeCards {}

describe('RatesPage', () => {
  let http: HttpTestingController;

  function create() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    TestBed.overrideComponent(RatesPage, {
      remove: { imports: [NgxEchartsDirective, RateCards] },
      add: { imports: [FakeChart, FakeCards] },
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(RatesPage);
    fixture.detectChanges();
    return fixture;
  }

  const history = () => http.expectOne((r) => r.url === '/api/exchange-rates');
  const row = (date: string) => ({ currency: 'USD', date, buyingRate: 42, sellingRate: 42.1, source: 'TCMB EVDS' });

  afterEach(() => http.verify());

  it('requests the last year of USD by default and renders the chart', () => {
    const fixture = create();
    const req = history();
    expect(req.request.params.get('currency')).toBe('USD');
    expect(req.request.params.get('from')).toMatch(/^\d{4}-\d{2}-\d{2}$/);
    req.flush([row('2026-11-23'), row('2026-11-24')]);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('.chart')).not.toBeNull();
  });

  it('reloads when currency or range changes', () => {
    const fixture = create();
    history().flush([row('2026-11-24')]);
    fixture.detectChanges();

    const buttons = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.toggle'));
    buttons.find((b) => b.textContent!.trim() === 'EUR')!.click();
    const eur = history();
    expect(eur.request.params.get('currency')).toBe('EUR');
    eur.flush([]);
    fixture.detectChanges();

    buttons.find((b) => b.textContent!.trim() === '3A')!.click();
    expect(history().request.params.get('currency')).toBe('EUR');
  });

  it('shows the empty state', () => {
    const fixture = create();
    history().flush([]);
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Henüz kur verisi yok');
  });

  it('shows the error state and retries', () => {
    const fixture = create();
    history().flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('[role="alert"]')).not.toBeNull();

    (element.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    history().flush([row('2026-11-24')]);
    fixture.detectChanges();
    expect(element.querySelector('.chart')).not.toBeNull();
  });
});
