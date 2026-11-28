import {
  LATENCY_WINDOW,
  formatLatency,
  latencyFrom,
  latencyStats,
  median,
  pushLatency,
  retryDelayMs,
  tokenExpiresWithin,
} from './realtime.logic';
import { BudgetThresholdCrossedMessage, thresholdToastText } from './realtime.models';

const jwt = (exp: number | undefined) =>
  `h.${btoa(JSON.stringify(exp === undefined ? {} : { exp })).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '')}.s`;

describe('retryDelayMs', () => {
  it('walks 0, 2, 5, 10, 30 seconds and then stays at 30 seconds forever', () => {
    expect([0, 1, 2, 3, 4, 5, 6, 100, 10_000].map(retryDelayMs)).toEqual([
      0, 2000, 5000, 10000, 30000, 30000, 30000, 30000, 30000,
    ]);
  });
});

describe('latency', () => {
  it('takes the middle value, or the mean of the middle two', () => {
    expect(median([])).toBe(0);
    expect(median([5])).toBe(5);
    expect(median([9, 1, 5])).toBe(5);
    expect(median([1, 2, 3, 10])).toBe(2.5);
  });

  it('keeps only the last 20 samples', () => {
    let samples: number[] = [];
    for (let i = 1; i <= 25; i++) samples = pushLatency(samples, i);
    expect(samples).toHaveLength(LATENCY_WINDOW);
    expect(samples[0]).toBe(6);
    expect(samples[19]).toBe(25);
  });

  it('reports latest and the median of the window, not of everything seen', () => {
    // 100 falls out of the window, so it must not drag the median up.
    let samples: number[] = [100];
    for (let i = 0; i < 20; i++) samples = pushLatency(samples, 10);
    samples = pushLatency(samples.slice(0, 19), 40);
    expect(latencyStats(samples)).toEqual({ latest: 40, median: 10, count: 20 });
    expect(latencyStats([])).toBeNull();
  });

  it('measures from the server stamp and ignores a missing or broken one', () => {
    const now = Date.parse('2026-11-28T10:00:00.250Z');
    expect(latencyFrom('2026-11-28T10:00:00.000Z', now)).toBe(250);
    expect(latencyFrom('nonsense', now)).toBeNull();
    expect(latencyFrom(undefined, now)).toBeNull();
  });

  it('formats in Turkish and never shows a negative number', () => {
    expect(formatLatency(1234.4)).toBe('1.234 ms');
    expect(formatLatency(-3)).toBe('0 ms');
  });
});

describe('tokenExpiresWithin', () => {
  const now = Date.parse('2026-11-28T10:00:00Z');
  const nowSeconds = now / 1000;

  it('is true inside the skew and false outside', () => {
    expect(tokenExpiresWithin(jwt(nowSeconds + 10), 30_000, now)).toBe(true);
    expect(tokenExpiresWithin(jwt(nowSeconds - 10), 30_000, now)).toBe(true);
    expect(tokenExpiresWithin(jwt(nowSeconds + 600), 30_000, now)).toBe(false);
  });

  it('treats tokens it cannot read as usable', () => {
    expect(tokenExpiresWithin('not-a-jwt', 30_000, now)).toBe(false);
    expect(tokenExpiresWithin(jwt(undefined), 30_000, now)).toBe(false);
  });
});

describe('thresholdToastText', () => {
  const message = (threshold: 80 | 100): BudgetThresholdCrossedMessage => ({
    publishedAt: '2026-11-28T10:00:00.000Z',
    budgetId: 'b',
    categoryId: 'c',
    categoryName: 'Kira',
    month: '2026-11',
    threshold,
    budget: 100,
    spent: threshold,
    usage: threshold / 100,
  });

  it('words the 80 and 100 percent cases', () => {
    expect(thresholdToastText(message(80))).toBe("Kira bütçesinin %80'ine ulaşıldı");
    expect(thresholdToastText(message(100))).toBe('Kira bütçesi aşıldı');
  });
});
