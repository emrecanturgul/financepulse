/** Waits in ms before each retry: immediately, then 2, 5, 10 s and every 30 s from there on, never giving up. */
const RETRY_DELAYS_MS = [0, 2000, 5000, 10000, 30000];

export function retryDelayMs(previousRetryCount: number): number {
  const index = Math.max(0, Math.min(previousRetryCount, RETRY_DELAYS_MS.length - 1));
  return RETRY_DELAYS_MS[index];
}

export const LATENCY_WINDOW = 20;

export interface LatencyStats {
  latest: number;
  median: number;
  count: number;
}

export function median(values: readonly number[]): number {
  if (values.length === 0) return 0;
  const sorted = [...values].sort((a, b) => a - b);
  const middle = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
}

/** Adds a sample and keeps only the last LATENCY_WINDOW ones; returns a new array. */
export function pushLatency(samples: readonly number[], value: number): number[] {
  return [...samples, value].slice(-LATENCY_WINDOW);
}

export function latencyStats(samples: readonly number[]): LatencyStats | null {
  if (samples.length === 0) return null;
  return { latest: samples[samples.length - 1], median: median(samples), count: samples.length };
}

/** Server-stamped publish time to "now" in ms; null when the stamp is missing or unparsable. */
export function latencyFrom(publishedAt: unknown, now: number): number | null {
  if (typeof publishedAt !== 'string') return null;
  const published = Date.parse(publishedAt);
  return Number.isNaN(published) ? null : now - published;
}

/** Same-machine clocks can disagree by a few ms; a negative latency is shown as 0. */
export function formatLatency(ms: number): string {
  return `${Math.max(0, Math.round(ms)).toLocaleString('tr-TR')} ms`;
}

/** Reads the exp claim without verifying it: it only decides if a refresh is due, the server still validates. */
export function tokenExpiresWithin(token: string, skewMs: number, now: number): boolean {
  try {
    const payload = token.split('.')[1];
    const json = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
    const exp = (JSON.parse(json) as { exp?: unknown }).exp;
    if (typeof exp !== 'number') return false;
    return exp * 1000 - now <= skewMs;
  } catch {
    // An unreadable token counts as valid; the server's answer is the real check.
    return false;
  }
}
