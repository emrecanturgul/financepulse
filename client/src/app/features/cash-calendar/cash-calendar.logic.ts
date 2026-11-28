import { addDays, toIsoDate } from '../../core/api/rates-api.service';
import {
  CreatePlannedCashFlowRequest,
  Frequency,
  PlannedCurrency,
  UpcomingItem,
} from '../../core/api/planned-cash-flows-api.service';

export const FREQUENCIES: Frequency[] = ['Once', 'Weekly', 'Monthly', 'Yearly'];

export const FREQUENCY_LABELS: Record<Frequency, string> = {
  Once: 'Tek sefer',
  Weekly: 'Haftalık',
  Monthly: 'Aylık',
  Yearly: 'Yıllık',
};

/** The end date only makes sense for items that repeat. */
export function isRepeating(frequency: Frequency): boolean {
  return frequency !== 'Once';
}

export interface PlannedFlowFormValue {
  categoryId: string;
  description: string;
  amount: number;
  currency: PlannedCurrency;
  frequency: Frequency;
  startDate: string;
  endDate: string;
}

/** Trims the text and drops the end date unless the item repeats (the API rejects it for "Once"). */
export function toCreateRequest(value: PlannedFlowFormValue): CreatePlannedCashFlowRequest {
  return {
    categoryId: value.categoryId,
    description: value.description.trim(),
    amount: value.amount,
    currency: value.currency,
    frequency: value.frequency,
    startDate: value.startDate,
    endDate: isRepeating(value.frequency) && value.endDate ? value.endDate : null,
  };
}

export interface CurrencyTotal {
  currency: PlannedCurrency;
  income: number;
  expense: number;
}

export interface WeekGroup {
  /** Monday of the week, ISO. */
  weekStart: string;
  /** Sunday of the week, ISO. */
  weekEnd: string;
  items: UpcomingItem[];
  /** Per currency: the upcoming list has no TRY equivalent, so currencies are never added together. */
  totals: CurrencyTotal[];
}

function parts(iso: string): [number, number, number] {
  const [year, month, day] = iso.split('-').map(Number);
  return [year, month, day];
}

/** Monday of the ISO week that contains the date (Turkish business weeks start on Monday). */
export function weekStart(iso: string): string {
  const [year, month, day] = parts(iso);
  const date = new Date(year, month - 1, day);
  const sinceMonday = (date.getDay() + 6) % 7;
  return toIsoDate(new Date(year, month - 1, day - sinceMonday));
}

export function sumByCurrency(items: readonly UpcomingItem[]): CurrencyTotal[] {
  const totals = new Map<PlannedCurrency, CurrencyTotal>();
  for (const item of items) {
    const total = totals.get(item.currency) ?? { currency: item.currency, income: 0, expense: 0 };
    if (item.type === 'Income') total.income += item.amount;
    else total.expense += item.amount;
    totals.set(item.currency, total);
  }
  // Cents arithmetic: summing floats like 0.1 + 0.2 would show 0,30000000000000004 in edge cases.
  return [...totals.values()].map((t) => ({
    currency: t.currency,
    income: Math.round(t.income * 100) / 100,
    expense: Math.round(t.expense * 100) / 100,
  }));
}

/** Groups by Monday-based week, weeks in date order, items keeping the order the API gave. */
export function groupByWeek(items: readonly UpcomingItem[]): WeekGroup[] {
  const groups = new Map<string, UpcomingItem[]>();
  for (const item of [...items].sort((a, b) => a.date.localeCompare(b.date))) {
    const start = weekStart(item.date);
    const list = groups.get(start);
    if (list) list.push(item);
    else groups.set(start, [item]);
  }
  return [...groups.entries()].map(([start, list]) => ({
    weekStart: start,
    weekEnd: addDays(start, 6),
    items: list,
    totals: sumByCurrency(list),
  }));
}

const dayMonth = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long' });
const dayMonthYear = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });

function toDate(iso: string): Date {
  const [year, month, day] = parts(iso);
  return new Date(year, month - 1, day);
}

/** "23 – 29 Kasım 2026", "30 Kasım – 6 Aralık 2026"; the year shows once unless the week spans two years. */
export function weekLabel(group: Pick<WeekGroup, 'weekStart' | 'weekEnd'>): string {
  const start = toDate(group.weekStart);
  const end = toDate(group.weekEnd);
  if (start.getFullYear() !== end.getFullYear()) return `${dayMonthYear.format(start)} – ${dayMonthYear.format(end)}`;
  if (start.getMonth() !== end.getMonth()) return `${dayMonth.format(start)} – ${dayMonthYear.format(end)}`;
  return `${start.getDate()} – ${dayMonthYear.format(end)}`;
}
