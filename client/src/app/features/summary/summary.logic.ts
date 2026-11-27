import { FxPosition } from '../../core/api/fx-positions-api.service';
import { CategoryBreakdownItem, SummaryBucket } from '../../core/api/reports-api.service';
import { formatMoney } from '../transactions/transactions.logic';

export type Direction = 'up' | 'down' | 'flat';

export interface MonthPair {
  current: SummaryBucket;
  previous: SummaryBucket | null;
}

/** The report ends with the running month; the bucket before it is last month. Null when there is no data. */
export function monthPair(buckets: readonly SummaryBucket[]): MonthPair | null {
  if (buckets.length === 0) return null;
  return { current: buckets[buckets.length - 1], previous: buckets.length > 1 ? buckets[buckets.length - 2] : null };
}

/** No transaction at all in the period: the empty state (all zeros) is not a dashboard. */
export function hasNoActivity(totals: { income: number; expense: number }, buckets: readonly SummaryBucket[]): boolean {
  return totals.income === 0 && totals.expense === 0 && buckets.every((b) => b.income === 0 && b.expense === 0);
}

export interface KpiChange {
  direction: Direction;
  amount: number;
  /** Null when last month was zero, so no percentage exists. */
  percent: number | null;
}

/** Differences below one kuruş are no change (decimal noise). */
export function kpiChange(current: number, previous: number): KpiChange {
  const amount = current - previous;
  const direction: Direction = Math.abs(amount) < 0.005 ? 'flat' : amount > 0 ? 'up' : 'down';
  return { direction, amount, percent: previous === 0 ? null : (amount / Math.abs(previous)) * 100 };
}

/** Whether the move is good for the owner: more income and less expense are good. */
export function isGoodChange(direction: Direction, higherIsBetter: boolean): boolean | null {
  if (direction === 'flat') return null;
  return (direction === 'up') === higherIsBetter;
}

const percentFormat = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 1 });

export const formatTry = (value: number): string => formatMoney(value, 'TRY');

/** Plain sentence under a KPI value; `asPercent` is false for net, where a percent of a negative base misleads. */
export function changeText(change: KpiChange | null, asPercent: boolean): string {
  if (!change) return 'Geçen ay için karşılaştırma yok';
  if (change.direction === 'flat') return 'Geçen ayla aynı';
  const word = change.direction === 'up' ? 'arttı' : 'azaldı';
  if (asPercent && change.percent !== null) return `Geçen aya göre %${percentFormat.format(Math.abs(change.percent))} ${word}`;
  if (asPercent) return 'Geçen ay kayıt yoktu';
  const sign = change.amount > 0 ? '+' : '−';
  return `Geçen aya göre ${sign}${formatTry(Math.abs(change.amount))}`;
}

export const CHANGE_ARROW: Record<Direction, string> = { up: '▲', down: '▼', flat: '■' };

export interface BreakdownRow {
  key: string;
  name: string;
  amount: number;
  share: number; // 0..1
  isOther: boolean;
}

/** Top categories as they come (already sorted by amount); the rest is folded into one "Diğer" row. */
export function groupCategories(items: readonly CategoryBreakdownItem[], top = 5): BreakdownRow[] {
  const rows = (list: readonly CategoryBreakdownItem[]): BreakdownRow[] =>
    list.map((i) => ({ key: i.categoryId, name: i.categoryName, amount: i.amount, share: i.share, isOther: false }));
  // Folding a single leftover into "Diğer" would hide a real name for no gain.
  if (items.length <= top + 1) return rows(items);
  const rest = items.slice(top);
  const amount = rest.reduce((sum, i) => sum + i.amount, 0);
  const share = rest.reduce((sum, i) => sum + i.share, 0);
  return [
    ...rows(items.slice(0, top)),
    { key: 'other', name: 'Diğer', amount: Math.round(amount * 100) / 100, share: Math.round(share * 10000) / 10000, isOther: true },
  ];
}

const shareFormat = new Intl.NumberFormat('tr-TR', { style: 'percent', maximumFractionDigits: 1 });
export const formatShare = (share: number): string => shareFormat.format(share);

// ---- foreign exchange ----

export interface FxExposure {
  /** TRY value of all valued liabilities. */
  liabilitiesTry: number;
  assetsTry: number;
  /** Positions without a rate; they are left out of the estimate. */
  unvaluedCount: number;
}

export function fxExposure(positions: readonly FxPosition[]): FxExposure {
  let liabilitiesTry = 0;
  let assetsTry = 0;
  let unvaluedCount = 0;
  for (const p of positions) {
    if (p.valueTry === null) unvaluedCount++;
    else if (p.kind === 'Liability') liabilitiesTry += p.valueTry;
    else assetsTry += p.valueTry;
  }
  return { liabilitiesTry, assetsTry, unvaluedCount };
}

/** Rough effect of a rate rise on the debt: the TRY value of liabilities times the percent. */
export function rateRiseImpact(liabilitiesTry: number, percent: number): number {
  return Math.round(liabilitiesTry * percent) / 100;
}

export function exposureSentence(exposure: FxExposure, percent = 10): string {
  if (exposure.liabilitiesTry <= 0) return 'Kayıtlı döviz borcunuz yok; kur artışı borcunuzu büyütmez.';
  return `Kur %${percent} artarsa borcunuz yaklaşık ${formatTry(rateRiseImpact(exposure.liabilitiesTry, percent))} artar.`;
}

export type NetPosition = 'liability' | 'asset' | 'balanced';

/** Negative net means more debt than receivables. */
export function netPosition(netTry: number | null): NetPosition | null {
  if (netTry === null) return null;
  return netTry < 0 ? 'liability' : netTry > 0 ? 'asset' : 'balanced';
}

export const NET_POSITION_TEXT: Record<NetPosition, string> = {
  liability: 'Borç fazlası',
  asset: 'Alacak fazlası',
  balanced: 'Dengede',
};

// ---- due dates ----

const DAY_MS = 86_400_000;

function isoToUtc(iso: string): number {
  const [year, month, day] = iso.split('-').map(Number);
  return Date.UTC(year, month - 1, day);
}

/** Whole calendar days from `today` to the due date; negative when it has passed. */
export function daysUntil(dueDate: string, today: string): number {
  return Math.round((isoToUtc(dueDate) - isoToUtc(today)) / DAY_MS);
}

export function dueText(dueDate: string | null, today: string): { text: string; overdue: boolean } | null {
  if (!dueDate) return null;
  const days = daysUntil(dueDate, today);
  if (days === 0) return { text: 'Bugün', overdue: false };
  if (days > 0) return { text: `${days} gün kaldı`, overdue: false };
  return { text: `${-days} gün geçti`, overdue: true };
}

// ---- chart ----

export interface SummaryChartColors {
  income: string;
  expense: string;
  net: string;
  text: string;
  muted: string;
  border: string;
}

/** Reads the palette from CSS custom properties so the chart follows the theme. */
export function readSummaryColors(element: Element): SummaryChartColors {
  const style = getComputedStyle(element);
  const get = (name: string, fallback: string) => style.getPropertyValue(name).trim() || fallback;
  return {
    income: get('--chart-1', '#1f5fbf'),
    expense: get('--chart-2', '#b45f06'),
    net: get('--text', '#1c2430'),
    text: get('--text', '#1c2430'),
    muted: get('--muted', '#5b6678'),
    border: get('--border', '#d9dee7'),
  };
}

const monthLabel = new Intl.DateTimeFormat('tr-TR', { month: 'short', year: '2-digit' });
const compact = new Intl.NumberFormat('tr-TR', { notation: 'compact', maximumFractionDigits: 1 });

export function bucketLabel(startIso: string): string {
  const [year, month, day] = startIso.split('-').map(Number);
  return monthLabel.format(new Date(year, month - 1, day));
}

/** Grouped income/expense bars with the net as a line on top. */
export function buildSummaryOption(buckets: readonly SummaryBucket[], colors: SummaryChartColors) {
  return {
    animation: false,
    textStyle: { color: colors.text },
    grid: { left: 8, right: 16, top: 40, bottom: 8, containLabel: true },
    legend: { top: 0, textStyle: { color: colors.text } },
    tooltip: {
      trigger: 'axis' as const,
      axisPointer: { type: 'shadow' as const },
      // Only a fixed label set and numbers are interpolated, so no server text reaches this HTML.
      formatter: (params: unknown) => {
        const items = params as { axisValueLabel: string; marker: string; seriesName: string; value: number }[];
        if (items.length === 0) return '';
        return [items[0].axisValueLabel, ...items.map((i) => `${i.marker} ${i.seriesName}: <b>${formatTry(i.value)}</b>`)].join('<br/>');
      },
    },
    xAxis: {
      type: 'category' as const,
      data: buckets.map((b) => bucketLabel(b.start)),
      axisLabel: { color: colors.muted },
      axisLine: { lineStyle: { color: colors.border } },
    },
    yAxis: {
      type: 'value' as const,
      axisLabel: { color: colors.muted, formatter: (value: number) => compact.format(value) },
      splitLine: { lineStyle: { color: colors.border } },
    },
    series: [
      { name: 'Gelir', type: 'bar' as const, data: buckets.map((b) => b.income), itemStyle: { color: colors.income } },
      { name: 'Gider', type: 'bar' as const, data: buckets.map((b) => b.expense), itemStyle: { color: colors.expense } },
      {
        name: 'Net',
        type: 'line' as const,
        data: buckets.map((b) => b.net),
        symbol: 'circle',
        symbolSize: 6,
        lineStyle: { width: 2, color: colors.net },
        itemStyle: { color: colors.net },
      },
    ],
  };
}

/** Screen-reader summary of the chart. */
export function chartSummary(buckets: readonly SummaryBucket[]): string {
  if (buckets.length === 0) return 'Gelir ve gider grafiği, veri yok.';
  const best = buckets.reduce((a, b) => (b.net > a.net ? b : a));
  return `Son ${buckets.length} ayın gelir, gider ve net grafiği. En iyi ay ${bucketLabel(best.start)}, net ${formatTry(best.net)}.`;
}
