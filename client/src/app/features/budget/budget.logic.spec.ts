import { barPercent, budgetState, currentMonth, formatPercent, isMonth, monthLabel, shiftMonth } from './budget.logic';

describe('budget logic', () => {
  describe('budgetState', () => {
    it('is normal below 80%', () => {
      expect(budgetState(0)).toBe('normal');
      expect(budgetState(0.7999)).toBe('normal');
    });

    it('is a warning from 80% up to and including 100%', () => {
      expect(budgetState(0.8)).toBe('warning');
      expect(budgetState(0.95)).toBe('warning');
      expect(budgetState(1)).toBe('warning');
    });

    it('is exceeded above 100%', () => {
      expect(budgetState(1.0001)).toBe('exceeded');
      expect(budgetState(2.5)).toBe('exceeded');
    });
  });

  it('caps the bar at 100% and floors it at 0', () => {
    expect(barPercent(0.42)).toBeCloseTo(42);
    expect(barPercent(1.8)).toBe(100);
    expect(barPercent(-0.1)).toBe(0);
  });

  it('formats usage as a Turkish percent', () => {
    expect(formatPercent(0.8256)).toBe('%83');
    expect(formatPercent(1.5)).toBe('%150');
  });

  describe('months', () => {
    it('builds the current month from local date parts', () => {
      expect(currentMonth(new Date(2026, 10, 27))).toBe('2026-11');
      expect(currentMonth(new Date(2027, 0, 1))).toBe('2027-01');
    });

    it('shifts across year boundaries', () => {
      expect(shiftMonth('2026-11', 1)).toBe('2026-12');
      expect(shiftMonth('2026-12', 1)).toBe('2027-01');
      expect(shiftMonth('2027-01', -1)).toBe('2026-12');
      expect(shiftMonth('2026-11', -11)).toBe('2025-12');
    });

    it('validates the YYYY-MM shape', () => {
      expect(isMonth('2026-11')).toBe(true);
      expect(isMonth('2026-13')).toBe(false);
      expect(isMonth('2026-1')).toBe(false);
      expect(isMonth('')).toBe(false);
    });

    it('labels months in Turkish', () => {
      expect(monthLabel('2026-11')).toBe('Kasım 2026');
      expect(monthLabel('2027-01')).toBe('Ocak 2027');
    });
  });
});
