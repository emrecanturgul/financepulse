import { FxPosition } from '../../core/api/fx-positions-api.service';
import { CategoryBreakdownItem, SummaryBucket } from '../../core/api/reports-api.service';
import {
  buildSummaryOption,
  changeText,
  chartSummary,
  daysUntil,
  dueText,
  exposureSentence,
  fxExposure,
  groupCategories,
  hasNoActivity,
  isGoodChange,
  kpiChange,
  monthPair,
  netPosition,
  rateRiseImpact,
  SummaryChartColors,
} from './summary.logic';

const bucket = (start: string, income: number, expense: number): SummaryBucket => ({
  start,
  end: start,
  income,
  expense,
  net: income - expense,
});

const item = (n: number, amount: number, share: number): CategoryBreakdownItem => ({
  categoryId: `c${n}`,
  categoryName: `Kategori ${n}`,
  amount,
  share,
  transactionCount: 1,
});

const position = (kind: 'Liability' | 'Asset', valueTry: number | null): FxPosition => ({
  id: Math.random().toString(),
  kind,
  amount: 100,
  currency: 'USD',
  counterparty: null,
  dueDate: null,
  rateUsed: valueTry === null ? null : 40,
  rateDate: null,
  valueTry,
});

// Intl uses a no-break space between the currency symbol and digits in some ICU versions.
const flat = (text: string) => text.replace(/\s/g, ' ');

describe('summary logic', () => {
  describe('monthPair', () => {
    it('is null for no buckets', () => expect(monthPair([])).toBeNull());

    it('takes the last bucket as this month and the one before as last month', () => {
      const pair = monthPair([bucket('2026-09-01', 1, 1), bucket('2026-10-01', 2, 1), bucket('2026-11-01', 3, 1)])!;
      expect(pair.current.start).toBe('2026-11-01');
      expect(pair.previous!.start).toBe('2026-10-01');
    });

    it('has no previous month when only one bucket exists', () => {
      expect(monthPair([bucket('2026-11-01', 3, 1)])!.previous).toBeNull();
    });
  });

  it('detects a company without any activity', () => {
    const empty = [bucket('2026-10-01', 0, 0), bucket('2026-11-01', 0, 0)];
    expect(hasNoActivity({ income: 0, expense: 0 }, empty)).toBe(true);
    expect(hasNoActivity({ income: 5, expense: 0 }, [bucket('2026-11-01', 5, 0)])).toBe(false);
  });

  describe('kpiChange', () => {
    it('computes percent against the previous value', () => {
      const change = kpiChange(150, 100);
      expect(change.direction).toBe('up');
      expect(change.percent).toBe(50);
      expect(change.amount).toBe(50);
    });

    it('uses the absolute base so a loss that shrinks reads as an increase', () => {
      const change = kpiChange(-50, -100);
      expect(change.direction).toBe('up');
      expect(change.percent).toBe(50);
    });

    it('has no percent when last month was zero', () => {
      expect(kpiChange(10, 0).percent).toBeNull();
    });

    it('treats sub-kuruş differences as no change', () => {
      expect(kpiChange(100.001, 100).direction).toBe('flat');
    });
  });

  it('judges good and bad by what the owner wants', () => {
    expect(isGoodChange('up', true)).toBe(true);
    expect(isGoodChange('up', false)).toBe(false);
    expect(isGoodChange('down', false)).toBe(true);
    expect(isGoodChange('flat', true)).toBeNull();
  });

  describe('changeText', () => {
    it('writes percent sentences in plain Turkish', () => {
      expect(changeText(kpiChange(112.5, 100), true)).toBe('Geçen aya göre %12,5 arttı');
      expect(changeText(kpiChange(80, 100), true)).toBe('Geçen aya göre %20 azaldı');
    });

    it('handles no comparison, no change and zero base', () => {
      expect(changeText(null, true)).toBe('Geçen ay için karşılaştırma yok');
      expect(changeText(kpiChange(100, 100), true)).toBe('Geçen ayla aynı');
      expect(changeText(kpiChange(10, 0), true)).toBe('Geçen ay kayıt yoktu');
    });

    it('shows a signed amount for net', () => {
      expect(flat(changeText(kpiChange(-100, -300), false))).toContain('+');
      expect(flat(changeText(kpiChange(-300, -100), false))).toContain('−');
    });
  });

  describe('groupCategories', () => {
    it('keeps everything when the list is short', () => {
      const rows = groupCategories([item(1, 50, 0.5), item(2, 30, 0.3), item(3, 20, 0.2)]);
      expect(rows.map((r) => r.name)).toEqual(['Kategori 1', 'Kategori 2', 'Kategori 3']);
      expect(rows.some((r) => r.isOther)).toBe(false);
    });

    it('does not fold a single leftover into Diğer', () => {
      const items = [1, 2, 3, 4, 5, 6].map((n) => item(n, 10, 0.1));
      expect(groupCategories(items)).toHaveLength(6);
    });

    it('folds the tail into one Diğer row with summed amount and share', () => {
      const items = [
        item(1, 400, 0.4),
        item(2, 200, 0.2),
        item(3, 100, 0.1),
        item(4, 100, 0.1),
        item(5, 80, 0.08),
        item(6, 60, 0.06),
        item(7, 40, 0.04),
        item(8, 20, 0.02),
      ];
      const rows = groupCategories(items);
      expect(rows).toHaveLength(6);
      const other = rows[5];
      expect(other.isOther).toBe(true);
      expect(other.name).toBe('Diğer');
      expect(other.amount).toBe(120);
      expect(other.share).toBe(0.12);
      expect(rows.reduce((s, r) => s + r.amount, 0)).toBe(1000);
    });

    it('returns nothing for no categories', () => expect(groupCategories([])).toEqual([]));
  });

  describe('fx exposure', () => {
    it('sums liabilities and assets and counts unvalued positions', () => {
      const exposure = fxExposure([position('Liability', 1000), position('Liability', 500), position('Asset', 300), position('Liability', null)]);
      expect(exposure).toEqual({ liabilitiesTry: 1500, assetsTry: 300, unvaluedCount: 1 });
    });

    it('estimates the effect of a rate rise on liabilities only', () => {
      expect(rateRiseImpact(1_000_000, 10)).toBe(100_000);
      const sentence = flat(exposureSentence({ liabilitiesTry: 1_000_000, assetsTry: 5, unvaluedCount: 0 }));
      expect(sentence).toContain('Kur %10 artarsa borcunuz yaklaşık');
      expect(sentence).toContain('100.000');
    });

    it('says so when there is no liability', () => {
      expect(exposureSentence({ liabilitiesTry: 0, assetsTry: 10, unvaluedCount: 0 })).toContain('döviz borcunuz yok');
    });

    it('classifies the net position', () => {
      expect(netPosition(-1)).toBe('liability');
      expect(netPosition(1)).toBe('asset');
      expect(netPosition(0)).toBe('balanced');
      expect(netPosition(null)).toBeNull();
    });
  });

  describe('due dates', () => {
    it('counts calendar days across month ends', () => {
      expect(daysUntil('2026-12-01', '2026-11-27')).toBe(4);
      expect(daysUntil('2026-11-20', '2026-11-27')).toBe(-7);
      expect(daysUntil('2026-11-27', '2026-11-27')).toBe(0);
    });

    it('is not fooled by the daylight-saving change', () => {
      expect(daysUntil('2026-04-01', '2026-03-01')).toBe(31);
    });

    it('words it in plain Turkish', () => {
      expect(dueText('2026-12-01', '2026-11-27')).toEqual({ text: '4 gün kaldı', overdue: false });
      expect(dueText('2026-11-20', '2026-11-27')).toEqual({ text: '7 gün geçti', overdue: true });
      expect(dueText('2026-11-27', '2026-11-27')).toEqual({ text: 'Bugün', overdue: false });
      expect(dueText(null, '2026-11-27')).toBeNull();
    });
  });

  describe('chart', () => {
    const colors: SummaryChartColors = { income: '#1', expense: '#2', net: '#3', text: '#4', muted: '#5', border: '#6' };
    const buckets = [bucket('2026-10-01', 100, 40), bucket('2026-11-01', 80, 90)];

    it('builds income and expense bars plus a net line over month labels', () => {
      const option = buildSummaryOption(buckets, colors);
      expect(option.xAxis.data).toHaveLength(2);
      expect(option.series.map((s) => [s.name, s.type])).toEqual([
        ['Gelir', 'bar'],
        ['Gider', 'bar'],
        ['Net', 'line'],
      ]);
      expect(option.series[0].data).toEqual([100, 80]);
      expect(option.series[1].data).toEqual([40, 90]);
      expect(option.series[2].data).toEqual([60, -10]);
    });

    it('formats the tooltip with tr-TR money and no server text', () => {
      const option = buildSummaryOption(buckets, colors);
      const html = option.tooltip.formatter([{ axisValueLabel: 'Kas 26', marker: '*', seriesName: 'Gelir', value: 1234.5 }]);
      expect(html).toContain('Kas 26');
      expect(flat(html)).toContain('1.234,50');
      expect(option.tooltip.formatter([])).toBe('');
    });

    it('describes the chart for screen readers', () => {
      expect(chartSummary([])).toContain('veri yok');
      expect(chartSummary(buckets)).toContain('Son 2 ayın');
    });
  });
});
