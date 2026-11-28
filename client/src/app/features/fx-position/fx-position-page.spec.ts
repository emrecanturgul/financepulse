import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FxPosition } from '../../core/api/fx-positions-api.service';
import { AuthService } from '../../core/auth/auth.service';
import { RealtimeService } from '../../core/realtime/realtime.service';
import { FakeRealtime } from '../../core/realtime/realtime.testing';
import { FxPositionPage } from './fx-position-page';

const position = (id: string, over: Partial<FxPosition> = {}): FxPosition => ({
  id,
  kind: 'Liability',
  amount: 1000,
  currency: 'USD',
  counterparty: 'Acme Ltd',
  dueDate: null,
  rateUsed: 40,
  rateDate: '2026-11-27',
  valueTry: 40000,
  ...over,
});

const summaryBody = {
  byCurrency: [
    { currency: 'USD', liabilities: 1000, assets: 200, net: -800, rateDate: '2026-11-27', netTry: -32000 },
    { currency: 'EUR', liabilities: 0, assets: 100, net: 100, rateDate: null, netTry: null },
  ],
  totalNetTry: -32000,
};

describe('FxPositionPage', () => {
  let http: HttpTestingController;
  let realtime: FakeRealtime;

  function create(manager: boolean) {
    realtime = new FakeRealtime();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { isManager: signal(manager) } },
        { provide: RealtimeService, useValue: realtime },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(FxPositionPage);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  const sum = () => http.expectOne('/api/fx-positions/summary');
  const list = () => http.expectOne({ method: 'GET', url: '/api/fx-positions' });
  const text = (root: HTMLElement) => (root.textContent ?? '').replace(/\s+/g, ' ');
  const button = (root: HTMLElement, label: string) =>
    Array.from(root.querySelectorAll('button')).find((b) => b.textContent!.trim() === label) as HTMLButtonElement | undefined;

  afterEach(() => http.verify());

  it('shows currency cards, the total and the position list with words and "Kur yok" for null valuation', () => {
    const { fixture, root } = create(false);
    sum().flush(summaryBody);
    list().flush([
      position('p1'),
      position('p2', { kind: 'Asset', rateUsed: null, rateDate: null, valueTry: null, currency: 'EUR', dueDate: '2000-01-01' }),
    ]);
    fixture.detectChanges();

    const content = text(root);
    expect(content).toContain('Toplam net');
    expect(content).toContain('32.000');
    expect(root.querySelectorAll('article.box')).toHaveLength(3); // total + 2 currencies
    expect(content).toContain('Borç');
    expect(content).toContain('Alacak');
    expect(content).toContain('Kur yok'); // EUR summary card and the unvalued row
    expect(content).toContain('gün geçti');
    expect(root.querySelectorAll('.badge.liability')).toHaveLength(1);
    expect(root.querySelectorAll('.badge.asset')).toHaveLength(1);
  });

  it('is read-only for a Viewer', () => {
    const { fixture, root } = create(false);
    sum().flush(summaryBody);
    list().flush([position('p1')]);
    fixture.detectChanges();
    expect(button(root, 'Yeni kayıt')).toBeUndefined();
    expect(button(root, 'Sil')).toBeUndefined();
  });

  it('lets a Manager delete after an in-page confirmation and reloads', () => {
    const { fixture, root } = create(true);
    sum().flush(summaryBody);
    list().flush([position('p1')]);
    fixture.detectChanges();

    button(root, 'Sil')!.click();
    fixture.detectChanges();
    expect(text(root)).toContain('Silinsin mi?');
    http.expectNone({ method: 'DELETE', url: '/api/fx-positions/p1' });

    button(root, 'Evet, sil')!.click();
    http.expectOne({ method: 'DELETE', url: '/api/fx-positions/p1' }).flush(null, { status: 204, statusText: 'No Content' });
    sum().flush({ byCurrency: [], totalNetTry: 0 });
    list().flush([]);
    fixture.detectChanges();
    expect(text(root)).toContain('Döviz kaydı silindi');
    expect(text(root)).toContain('Henüz döviz kaydı yok');
  });

  it('lets a Manager add a position and sends optional fields only when filled', () => {
    const { fixture, root } = create(true);
    sum().flush({ byCurrency: [], totalNetTry: 0 });
    list().flush([]);
    fixture.detectChanges();

    button(root, 'Yeni kayıt')!.click();
    fixture.detectChanges();
    const amount = root.querySelector('#fx-amount') as HTMLInputElement;
    amount.value = '2500.5';
    amount.dispatchEvent(new Event('input'));
    (root.querySelector('#fx-currency') as HTMLSelectElement).value = 'EUR';
    (root.querySelector('#fx-currency') as HTMLSelectElement).dispatchEvent(new Event('change'));
    (button(root, 'Kaydet') as HTMLButtonElement).click();

    const post = http.expectOne({ method: 'POST', url: '/api/fx-positions' });
    expect(post.request.body).toEqual({ kind: 'Liability', amount: 2500.5, currency: 'EUR' });
    post.flush(position('new'));
    sum().flush(summaryBody);
    list().flush([position('new')]);
    fixture.detectChanges();
    expect(text(root)).toContain('Döviz kaydı eklendi');
  });

  it('blocks an empty form and shows the field error', () => {
    const { fixture, root } = create(true);
    sum().flush({ byCurrency: [], totalNetTry: 0 });
    list().flush([]);
    fixture.detectChanges();
    button(root, 'Yeni kayıt')!.click();
    fixture.detectChanges();
    button(root, 'Kaydet')!.click();
    fixture.detectChanges();
    http.expectNone({ method: 'POST', url: '/api/fx-positions' });
    expect(text(root)).toContain('Bu alan zorunludur');
  });

  it('retries the list on its own after an error', () => {
    const { fixture, root } = create(false);
    sum().flush(summaryBody);
    list().flush({}, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(text(root)).toContain('Döviz kayıtları şu anda alınamadı');
    expect(text(root)).toContain('Toplam net');

    button(root, 'Tekrar dene')!.click();
    list().flush([position('p1')]);
    fixture.detectChanges();
    expect(root.querySelectorAll('tbody tr')).toHaveLength(1);
  });

  describe('live updates', () => {
    const message = { publishedAt: new Date().toISOString(), rates: [] };

    function loaded() {
      const view = create(false);
      sum().flush(summaryBody);
      list().flush([position('p1')]);
      view.fixture.detectChanges();
      return view;
    }

    it('refetches summary and list on ratesUpdated and shows the new TRY values in place', () => {
      const { fixture, root } = loaded();
      realtime.rates.next(message);
      fixture.detectChanges();
      // No loading flash: the old total is still on screen.
      expect(text(root)).toContain('32.000');

      sum().flush({ ...summaryBody, totalNetTry: -48000 });
      list().flush([position('p1', { valueTry: 60000, rateUsed: 60 })]);
      fixture.detectChanges();
      expect(text(root)).toContain('48.000');
      expect(text(root)).toContain('60.000');
    });

    it('refetches once after a reconnect', () => {
      loaded();
      realtime.reconnect.next();
      sum().flush(summaryBody);
      list().flush([position('p1')]);
    });
  });
});
