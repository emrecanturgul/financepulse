import { UpcomingItem } from '../../core/api/planned-cash-flows-api.service';
import {
  FREQUENCY_LABELS,
  groupByWeek,
  isRepeating,
  sumByCurrency,
  toCreateRequest,
  weekLabel,
  weekStart,
} from './cash-calendar.logic';

function item(date: string, type: 'Income' | 'Expense', amount: number, currency: 'TRY' | 'USD' | 'EUR' = 'TRY'): UpcomingItem {
  return { plannedCashFlowId: 'p', date, description: 'x', categoryName: 'k', type, amount, currency };
}

describe('cash calendar logic', () => {
  it('labels frequencies in Turkish', () => {
    expect(FREQUENCY_LABELS).toEqual({ Once: 'Tek sefer', Weekly: 'Haftalık', Monthly: 'Aylık', Yearly: 'Yıllık' });
  });

  it('only repeating frequencies allow an end date', () => {
    expect(isRepeating('Once')).toBe(false);
    expect(isRepeating('Weekly')).toBe(true);
    expect(isRepeating('Monthly')).toBe(true);
    expect(isRepeating('Yearly')).toBe(true);
  });

  describe('toCreateRequest', () => {
    const base = {
      categoryId: 'c1',
      description: '  Kira ',
      amount: 25000,
      currency: 'TRY' as const,
      startDate: '2026-12-01',
      endDate: '2027-12-01',
    };

    it('drops the end date for a one-off item', () => {
      expect(toCreateRequest({ ...base, frequency: 'Once' }).endDate).toBeNull();
    });

    it('keeps the end date for repeating items and sends null when it is empty', () => {
      expect(toCreateRequest({ ...base, frequency: 'Monthly' }).endDate).toBe('2027-12-01');
      expect(toCreateRequest({ ...base, frequency: 'Monthly', endDate: '' }).endDate).toBeNull();
    });

    it('trims the description', () => {
      expect(toCreateRequest({ ...base, frequency: 'Once' }).description).toBe('Kira');
    });
  });

  describe('weekStart', () => {
    it('returns the Monday of the week', () => {
      expect(weekStart('2026-11-27')).toBe('2026-11-23'); // Friday
      expect(weekStart('2026-11-23')).toBe('2026-11-23'); // Monday
      expect(weekStart('2026-11-29')).toBe('2026-11-23'); // Sunday belongs to the week before Monday
      expect(weekStart('2026-11-30')).toBe('2026-11-30');
    });

    it('crosses month and year boundaries', () => {
      expect(weekStart('2027-01-01')).toBe('2026-12-28'); // Friday
    });
  });

  describe('groupByWeek', () => {
    it('groups by Monday-based week in date order with per-currency in/out totals', () => {
      const groups = groupByWeek([
        item('2026-12-02', 'Expense', 100.1),
        item('2026-11-27', 'Income', 500),
        item('2026-11-29', 'Expense', 200),
        item('2026-12-04', 'Expense', 0.2),
        item('2026-12-03', 'Income', 10, 'USD'),
      ]);
      expect(groups.map((g) => g.weekStart)).toEqual(['2026-11-23', '2026-11-30']);
      expect(groups[0].weekEnd).toBe('2026-11-29');
      expect(groups[0].items.map((i) => i.date)).toEqual(['2026-11-27', '2026-11-29']);
      expect(groups[0].totals).toEqual([{ currency: 'TRY', income: 500, expense: 200 }]);
      expect(groups[1].totals).toEqual([
        { currency: 'TRY', income: 0, expense: 100.3 },
        { currency: 'USD', income: 10, expense: 0 },
      ]);
    });

    it('returns no groups for no items', () => {
      expect(groupByWeek([])).toEqual([]);
    });
  });

  it('sumByCurrency never mixes currencies', () => {
    expect(
      sumByCurrency([item('2026-12-01', 'Income', 5, 'EUR'), item('2026-12-01', 'Expense', 3, 'USD')]),
    ).toEqual([
      { currency: 'EUR', income: 5, expense: 0 },
      { currency: 'USD', income: 0, expense: 3 },
    ]);
  });

  describe('weekLabel', () => {
    it('shows one month and year when the week sits inside a month', () => {
      expect(weekLabel({ weekStart: '2026-11-23', weekEnd: '2026-11-29' })).toBe('23 – 29 Kasım 2026');
    });

    it('names both months when the week spans two', () => {
      expect(weekLabel({ weekStart: '2026-11-30', weekEnd: '2026-12-06' })).toBe('30 Kasım – 6 Aralık 2026');
    });

    it('names both years when the week spans New Year', () => {
      expect(weekLabel({ weekStart: '2026-12-28', weekEnd: '2027-01-03' })).toBe('28 Aralık 2026 – 3 Ocak 2027');
    });
  });
});
