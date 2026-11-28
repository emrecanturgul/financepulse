import { ExchangeRate, FxCurrency, toIsoDate } from '../../core/api/rates-api.service';

export type Direction = 'up' | 'down' | 'flat';

export interface RateChange {
  amount: number;
  percent: number;
  direction: Direction;
}

export interface RateCardData {
  currency: FxCurrency;
  rate: ExchangeRate;
  /** Last published rate before this one; kept so a live update can recompute the change. */
  previous: ExchangeRate | null;
  change: RateChange | null;
}

export const CURRENCY_LABELS: Record<FxCurrency, string> = { USD: 'ABD Doları', EUR: 'Euro' };

export const RANGES = [
  { key: '1A', months: 1 },
  { key: '3A', months: 3 },
  { key: '6A', months: 6 },
  { key: '1Y', months: 12 },
  { key: '3Y', months: 36 },
] as const;
export type RangeKey = (typeof RANGES)[number]['key'];

const rateFormat = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 4, maximumFractionDigits: 4 });
const percentFormat = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const dateFormat = new Intl.DateTimeFormat('tr-TR', { day: 'numeric', month: 'long', year: 'numeric' });
const tooltipDate = new Intl.DateTimeFormat('tr-TR', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  weekday: 'long',
});
const axisDate = new Intl.DateTimeFormat('tr-TR', { month: 'short', year: '2-digit' });

export const formatRate = (value: number): string => rateFormat.format(value);

function parseIso(iso: string): Date {
  // Built from parts so the day never shifts with the time zone.
  const [year, month, day] = iso.split('-').map(Number);
  return new Date(year, month - 1, day);
}

export const formatDate = (iso: string): string => dateFormat.format(parseIso(iso));

/** Change of the selling rate against the previous published day. */
export function computeChange(current: ExchangeRate, previous: ExchangeRate | null): RateChange | null {
  if (!previous || previous.sellingRate === 0) return null;
  const amount = current.sellingRate - previous.sellingRate;
  // Rates carry 4 decimals; anything below half of the last digit is no real move.
  const direction: Direction = Math.abs(amount) < 0.00005 ? 'flat' : amount > 0 ? 'up' : 'down';
  return { amount, percent: (amount / previous.sellingRate) * 100, direction };
}

export const DIRECTION_TEXT: Record<Direction, { arrow: string; word: string }> = {
  up: { arrow: '▲', word: 'Yükseldi' },
  down: { arrow: '▼', word: 'Düştü' },
  flat: { arrow: '■', word: 'Değişmedi' },
};

export function formatChange(change: RateChange): string {
  if (change.direction === 'flat') return '';
  const sign = change.amount > 0 ? '+' : '−';
  return `${sign}${rateFormat.format(Math.abs(change.amount))} (${sign}%${percentFormat.format(Math.abs(change.percent))})`;
}

export function isSimulation(source: string): boolean {
  // The Turkish locale lower-cases "İ" correctly, so "SİMÜLASYON" matches too.
  const text = source.toLocaleLowerCase('tr-TR');
  return text.includes('simül') || text.includes('simul');
}

export const sourceLine = (source: string): string =>
  isSimulation(source) ? 'Kaynak: Simülasyon (gerçek TCMB verisi değil)' : 'Kaynak: TCMB EVDS';

export function rangeFrom(range: RangeKey, today: Date): string {
  const months = RANGES.find((r) => r.key === range)!.months;
  const start = new Date(today.getFullYear(), today.getMonth() - months, today.getDate());
  // Month overflow (31 March minus 1 month) lands in the next month; step back to the month end.
  const expectedMonth = (((today.getMonth() - months) % 12) + 12) % 12;
  if (start.getMonth() !== expectedMonth) start.setDate(0);
  return toIsoDate(start);
}

export interface ChartColors {
  buying: string;
  selling: string;
  text: string;
  muted: string;
  border: string;
}

/** Reads the palette from the CSS custom properties so the chart follows the theme. */
export function readChartColors(element: Element): ChartColors {
  const style = getComputedStyle(element);
  const get = (name: string, fallback: string) => style.getPropertyValue(name).trim() || fallback;
  return {
    buying: get('--chart-1', '#1f5fbf'),
    selling: get('--chart-2', '#b45f06'),
    text: get('--text', '#1c2430'),
    muted: get('--muted', '#5b6678'),
    border: get('--border', '#d9dee7'),
  };
}

/** Builds the line-chart option; series are [timestamp, value] pairs on a time axis. */
export function buildHistoryOption(rows: readonly ExchangeRate[], colors: ChartColors) {
  const series = (name: string, color: string, pick: (row: ExchangeRate) => number) => ({
    name,
    type: 'line' as const,
    data: rows.map((row): [number, number] => [parseIso(row.date).getTime(), pick(row)]),
    showSymbol: false,
    sampling: 'lttb' as const,
    lineStyle: { width: 2, color },
    itemStyle: { color },
  });

  return {
    animation: false,
    textStyle: { color: colors.text },
    grid: { left: 8, right: 16, top: 40, bottom: 70, containLabel: true },
    legend: { top: 0, textStyle: { color: colors.text } },
    tooltip: {
      trigger: 'axis' as const,
      // Only numbers and a fixed label set are interpolated, so no server text reaches this HTML.
      formatter: (params: unknown) => {
        const items = params as { axisValue: number; marker: string; seriesName: string; value: [number, number] }[];
        if (items.length === 0) return '';
        const lines = items.map((item) => `${item.marker} ${item.seriesName}: <b>${formatRate(item.value[1])}</b>`);
        return [tooltipDate.format(new Date(items[0].axisValue)), ...lines].join('<br/>');
      },
    },
    xAxis: {
      type: 'time' as const,
      axisLabel: { color: colors.muted, formatter: (value: number) => axisDate.format(value) },
      axisLine: { lineStyle: { color: colors.border } },
    },
    yAxis: {
      type: 'value' as const,
      scale: true,
      axisLabel: { color: colors.muted, formatter: (value: number) => formatRate(value) },
      splitLine: { lineStyle: { color: colors.border } },
    },
    dataZoom: [
      { type: 'inside' as const, filterMode: 'none' as const },
      {
        type: 'slider' as const,
        height: 24,
        bottom: 12,
        filterMode: 'none' as const,
        textStyle: { color: colors.muted },
        borderColor: colors.border,
      },
    ],
    series: [
      series('Alış', colors.buying, (row) => row.buyingRate),
      series('Satış', colors.selling, (row) => row.sellingRate),
    ],
  };
}
