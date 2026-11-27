import { Params } from '@angular/router';
import { CategoryType } from '../../core/api/categories-api.service';
import {
  TransactionCurrency,
  TransactionQuery,
  TransactionSort,
} from '../../core/api/transactions-api.service';

export const PAGE_SIZES = [25, 50, 100] as const;
export const DEFAULT_PAGE_SIZE = 50;
export const DEFAULT_SORT: TransactionSort = '-date';
export const CURRENCIES: TransactionCurrency[] = ['TRY', 'USD', 'EUR'];

/** Everything the list screen shows is derived from this; the URL query string is its only store. */
export interface TransactionFilters {
  from: string;
  to: string;
  categoryId: string;
  type: CategoryType | '';
  currency: TransactionCurrency | '';
  search: string;
  sort: TransactionSort;
  page: number;
  pageSize: number;
}

export const EMPTY_FILTERS: TransactionFilters = {
  from: '',
  to: '',
  categoryId: '',
  type: '',
  currency: '',
  search: '',
  sort: DEFAULT_SORT,
  page: 1,
  pageSize: DEFAULT_PAGE_SIZE,
};

const ISO_DATE = /^\d{4}-\d{2}-\d{2}$/;
const SORTS: TransactionSort[] = ['date', '-date', 'amount', '-amount'];

type Reader = (key: string) => string | null;

/** Reads the URL defensively: a hand-edited or stale link falls back to defaults instead of breaking. */
export function filtersFromParams(read: Reader): TransactionFilters {
  const text = (key: string) => (read(key) ?? '').trim();
  const date = (key: string) => (ISO_DATE.test(text(key)) ? text(key) : '');
  const type = text('type');
  const currency = text('currency');
  const sort = text('sort') as TransactionSort;
  const page = Number(text('page'));
  const pageSize = Number(text('pageSize'));

  return {
    from: date('from'),
    to: date('to'),
    categoryId: text('categoryId'),
    type: type === 'Income' || type === 'Expense' ? type : '',
    currency: (CURRENCIES as string[]).includes(currency) ? (currency as TransactionCurrency) : '',
    search: text('search'),
    sort: SORTS.includes(sort) ? sort : DEFAULT_SORT,
    page: Number.isInteger(page) && page >= 1 ? page : 1,
    pageSize: (PAGE_SIZES as readonly number[]).includes(pageSize) ? pageSize : DEFAULT_PAGE_SIZE,
  };
}

/** Query string for the address bar: defaults and empty values are omitted so links stay short. */
export function filtersToParams(filters: TransactionFilters): Params {
  const params: Params = {};
  if (filters.from) params['from'] = filters.from;
  if (filters.to) params['to'] = filters.to;
  if (filters.categoryId) params['categoryId'] = filters.categoryId;
  if (filters.type) params['type'] = filters.type;
  if (filters.currency) params['currency'] = filters.currency;
  if (filters.search) params['search'] = filters.search;
  if (filters.sort !== DEFAULT_SORT) params['sort'] = filters.sort;
  if (filters.page > 1) params['page'] = String(filters.page);
  if (filters.pageSize !== DEFAULT_PAGE_SIZE) params['pageSize'] = String(filters.pageSize);
  return params;
}

/** Request for the API: always explicit about sort and paging, empty filters left out. */
export function filtersToQuery(filters: TransactionFilters): TransactionQuery {
  return {
    from: filters.from || undefined,
    to: filters.to || undefined,
    categoryId: filters.categoryId || undefined,
    type: filters.type || undefined,
    currency: filters.currency || undefined,
    search: filters.search || undefined,
    sort: filters.sort,
    page: filters.page,
    pageSize: filters.pageSize,
  };
}

/** Changing a filter, the sort or the page size starts again from page 1. */
export function withChange(
  filters: TransactionFilters,
  change: Partial<TransactionFilters>,
): TransactionFilters {
  const pageChange = 'page' in change;
  return { ...filters, ...change, page: pageChange ? (change.page as number) : 1 };
}

/** First click on a column sorts descending (newest / largest first), the next one flips it. */
export function nextSort(current: TransactionSort, column: 'date' | 'amount'): TransactionSort {
  return current === `-${column}` ? column : (`-${column}` as TransactionSort);
}

export function sortDirection(
  current: TransactionSort,
  column: 'date' | 'amount',
): 'ascending' | 'descending' | 'none' {
  if (current === column) return 'ascending';
  if (current === `-${column}`) return 'descending';
  return 'none';
}

export function hasActiveFilters(filters: TransactionFilters): boolean {
  return !!(filters.from || filters.to || filters.categoryId || filters.type || filters.currency || filters.search);
}

export function totalPages(totalCount: number, pageSize: number): number {
  return Math.max(1, Math.ceil(totalCount / pageSize));
}

/** Rows shown on the page as "first-last"; zeros when there is nothing. */
export function pageRange(page: number, pageSize: number, itemCount: number): { first: number; last: number } {
  if (itemCount === 0) return { first: 0, last: 0 };
  const first = (page - 1) * pageSize + 1;
  return { first, last: first + itemCount - 1 };
}

// ---- formatting (display only; the wire format stays ISO and invariant) ----

const moneyFormats = new Map<string, Intl.NumberFormat>();
export function formatMoney(value: number, currency: string): string {
  let format = moneyFormats.get(currency);
  if (!format) {
    format = new Intl.NumberFormat('tr-TR', { style: 'currency', currency });
    moneyFormats.set(currency, format);
  }
  return format.format(value);
}

const countFormat = new Intl.NumberFormat('tr-TR');
export const formatCount = (value: number): string => countFormat.format(value);

const shortDate = new Intl.DateTimeFormat('tr-TR', { day: '2-digit', month: '2-digit', year: 'numeric' });
export function formatShortDate(iso: string): string {
  const [year, month, day] = iso.split('-').map(Number);
  return shortDate.format(new Date(year, month - 1, day));
}
