export type BudgetState = 'normal' | 'warning' | 'exceeded';

export const WARNING_THRESHOLD = 0.8;

export const BUDGET_STATE_LABELS: Record<BudgetState, string> = {
  normal: 'Normal',
  warning: 'Dikkat',
  exceeded: 'Aşıldı',
};

/** Below 80% normal, 80% up to and including 100% warning, above 100% exceeded. */
export function budgetState(usage: number): BudgetState {
  if (usage > 1) return 'exceeded';
  if (usage >= WARNING_THRESHOLD) return 'warning';
  return 'normal';
}

/** Bar width is capped at 100% so an overspent budget does not overflow its track. */
export function barPercent(usage: number): number {
  return Math.max(0, Math.min(100, usage * 100));
}

const percentFormat = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0 });
export const formatPercent = (usage: number): string => `%${percentFormat.format(usage * 100)}`;

// ---- months are "YYYY-MM" text everywhere; no Date objects, so no time zone shifts ----

export const MONTH_PATTERN = /^\d{4}-(0[1-9]|1[0-2])$/;

export function isMonth(value: string): boolean {
  return MONTH_PATTERN.test(value);
}

export function currentMonth(today: Date = new Date()): string {
  return `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}`;
}

export function shiftMonth(month: string, delta: number): string {
  const [year, number] = month.split('-').map(Number);
  const index = year * 12 + (number - 1) + delta;
  return `${Math.floor(index / 12)}-${String((index % 12) + 1).padStart(2, '0')}`;
}

const monthFormat = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric' });
/** "Kasım 2026" */
export function monthLabel(month: string): string {
  const [year, number] = month.split('-').map(Number);
  return monthFormat.format(new Date(year, number - 1, 1));
}
