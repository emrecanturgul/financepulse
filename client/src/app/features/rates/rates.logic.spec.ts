import { ExchangeRate } from '../../core/api/rates-api.service';
import {
  buildHistoryOption,
  computeChange,
  formatChange,
  formatDate,
  formatRate,
  isSimulation,
  rangeFrom,
  sourceLine,
} from './rates.logic';

const rate = (sellingRate: number, date = '2026-11-24', source = 'TCMB EVDS'): ExchangeRate => ({
  currency: 'USD',
  date,
  buyingRate: sellingRate - 0.1,
  sellingRate,
  source,
});

describe('rates logic', () => {
  it('computes an upward change on the selling rate', () => {
    const change = computeChange(rate(42.5), rate(42.0))!;
    expect(change.direction).toBe('up');
    expect(change.amount).toBeCloseTo(0.5, 6);
    expect(change.percent).toBeCloseTo(1.1905, 3);
  });

  it('computes a downward change', () => {
    expect(computeChange(rate(41.0), rate(42.0))!.direction).toBe('down');
  });

  it('treats an unchanged rate as flat', () => {
    expect(computeChange(rate(42), rate(42))!.direction).toBe('flat');
  });

  it('has no change without a previous day', () => {
    expect(computeChange(rate(42), null)).toBeNull();
  });

  it('formats numbers and dates in Turkish', () => {
    expect(formatRate(1234.5)).toBe('1.234,5000');
    expect(formatDate('2026-11-24')).toBe('24 Kasım 2026');
    expect(formatChange(computeChange(rate(42.5), rate(42.0))!)).toBe('+0,5000 (+%1,19)');
    expect(formatChange(computeChange(rate(41.5), rate(42.0))!)).toBe('−0,5000 (−%1,19)');
  });

  it('picks the source line from the source name', () => {
    expect(sourceLine('TCMB EVDS')).toBe('Kaynak: TCMB EVDS');
    expect(sourceLine('Simülasyon')).toBe('Kaynak: Simülasyon (gerçek TCMB verisi değil)');
    expect(isSimulation('SİMÜLASYON')).toBe(true);
    expect(isSimulation('simulation')).toBe(true);
  });

  it('computes range starts and clamps month ends', () => {
    expect(rangeFrom('1Y', new Date(2026, 10, 25))).toBe('2025-11-25');
    expect(rangeFrom('3Y', new Date(2026, 10, 25))).toBe('2023-11-25');
    expect(rangeFrom('1A', new Date(2026, 2, 31))).toBe('2026-02-28');
    expect(rangeFrom('3A', new Date(2026, 0, 15))).toBe('2025-10-15');
  });

  it('builds buying and selling series and a Turkish tooltip', () => {
    const colors = { buying: '#111', selling: '#222', text: '#000', muted: '#333', border: '#444' };
    const option = buildHistoryOption([rate(42, '2026-11-23'), rate(42.5, '2026-11-24')], colors);
    expect(option.series.map((s) => s.name)).toEqual(['Alış', 'Satış']);
    expect(option.series[1].data.map((p) => p[1])).toEqual([42, 42.5]);

    const text = option.tooltip.formatter([
      { axisValue: new Date(2026, 10, 24).getTime(), marker: '', seriesName: 'Satış', value: [0, 42.5] },
    ]);
    expect(text).toContain('24 Kasım 2026');
    expect(text).toContain('42,5000');
  });

  it('builds an empty series for no rows', () => {
    const colors = { buying: '', selling: '', text: '', muted: '', border: '' };
    expect(buildHistoryOption([], colors).series[0].data).toEqual([]);
  });
});
