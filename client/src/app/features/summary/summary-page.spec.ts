import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgxEchartsDirective } from 'ngx-echarts';
import { RateCards } from '../rates/rate-cards';
import { SummaryPage } from './summary-page';

// jsdom has no canvas, so the chart directive and the rate cards are replaced by inert stand-ins.
@Component({ selector: '[echarts]', template: '' })
class FakeChart {
  readonly options = input<unknown>();
}
@Component({ selector: 'app-rate-cards', template: '' })
class FakeCards {
  readonly compact = input(false);
}

const bucket = (start: string, income: number, expense: number) => ({ start, end: start, income, expense, net: income - expense });

const summaryBody = {
  from: '2025-12-01',
  to: '2026-11-27',
  groupBy: 'month',
  totals: { income: 2000, expense: 1500, net: 500 },
  buckets: [bucket('2026-10-01', 1000, 1000), bucket('2026-11-01', 1000, 500)],
};

const breakdownBody = (n: number) => ({
  from: '2025-12-01',
  to: '2026-11-27',
  type: 'Expense',
  total: n * 100,
  items: Array.from({ length: n }, (_, i) => ({
    categoryId: `c${i}`,
    categoryName: `Gider ${i + 1}`,
    amount: 100,
    share: 1 / n,
    transactionCount: 1,
  })),
});

const fxSummary = { byCurrency: [], totalNetTry: -1000 };
const fxList = [
  { id: 'p1', kind: 'Liability', amount: 100, currency: 'USD', counterparty: null, dueDate: null, rateUsed: 40, rateDate: '2026-11-27', valueTry: 4000 },
];

describe('SummaryPage', () => {
  let http: HttpTestingController;

  function create() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
    TestBed.overrideComponent(SummaryPage, {
      remove: { imports: [NgxEchartsDirective, RateCards] },
      add: { imports: [FakeChart, FakeCards] },
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SummaryPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  const summary = () => http.expectOne((r) => r.url === '/api/reports/summary');
  const categories = () => http.expectOne((r) => r.url === '/api/reports/categories');
  const fxSum = () => http.expectOne('/api/fx-positions/summary');
  const fxPos = () => http.expectOne('/api/fx-positions');
  const text = (root: HTMLElement) => (root.textContent ?? '').replace(/\s+/g, ' ');

  afterEach(() => http.verify());

  it('fills KPI cards, chart, breakdown and the fx sentence', () => {
    const { fixture, root } = create();
    summary().flush(summaryBody);
    categories().flush(breakdownBody(8));
    fxSum().flush(fxSummary);
    fxPos().flush(fxList);
    fixture.detectChanges();

    const content = text(root);
    expect(content).toContain('Bu ay gelir');
    expect(content).toContain('Bu ay gider');
    expect(content).toContain('Geçen aya göre %50 azaldı'); // expense fell 1000 -> 500
    expect(content).toContain('Son 12 ay net');
    expect(content).toContain('Kur %10 artarsa borcunuz yaklaşık');
    expect(content).toContain('kaba bir tahmin');
    expect(root.querySelector('.chart')).not.toBeNull();
    // 8 categories -> top 5 + Diğer
    expect(root.querySelectorAll('.breakdown li')).toHaveLength(6);
    expect(content).toContain('Diğer');
  });

  it('shows the empty state with a link to /islemler when there are no transactions', () => {
    const { fixture, root } = create();
    summary().flush({ ...summaryBody, totals: { income: 0, expense: 0, net: 0 }, buckets: [bucket('2026-11-01', 0, 0)] });
    categories().flush({ ...breakdownBody(0), total: 0 });
    fxSum().flush({ byCurrency: [], totalNetTry: 0 });
    fxPos().flush([]);
    fixture.detectChanges();

    expect(text(root)).toContain('Henüz işlem kaydınız yok');
    expect(root.querySelector('a[href="/islemler"]')).not.toBeNull();
    expect(root.querySelector('.chart')).toBeNull();
  });

  it('keeps the rest of the page when one widget fails, and retries only that widget', () => {
    const { fixture, root } = create();
    summary().flush(summaryBody);
    categories().flush({ title: 'x' }, { status: 500, statusText: 'Server Error' });
    fxSum().flush(fxSummary);
    fxPos().flush(fxList);
    fixture.detectChanges();

    expect(text(root)).toContain('Gider dağılımı alınamadı');
    expect(text(root)).toContain('Bu ay gelir');
    expect(root.querySelectorAll('[role="alert"]')).toHaveLength(1);

    (root.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    categories().flush(breakdownBody(2));
    fixture.detectChanges();
    expect(root.querySelectorAll('.breakdown li')).toHaveLength(2);
    expect(root.querySelector('[role="alert"]')).toBeNull();
  });

  it('shows an error for the fx widget alone when the fx request fails', () => {
    const { fixture, root } = create();
    summary().flush(summaryBody);
    categories().flush(breakdownBody(2));
    fxPos().flush(fxList);
    fxSum().flush({}, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(text(root)).toContain('Döviz durumu şu anda alınamadı');
    expect(text(root)).toContain('Bu ay gelir');
  });
});
