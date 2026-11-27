import {
  DEFAULT_PAGE_SIZE,
  EMPTY_FILTERS,
  filtersFromParams,
  filtersToParams,
  filtersToQuery,
  formatMoney,
  formatShortDate,
  hasActiveFilters,
  nextSort,
  pageRange,
  sortDirection,
  totalPages,
  withChange,
} from './transactions.logic';

const fromMap = (map: Record<string, string>) => filtersFromParams((key) => map[key] ?? null);

describe('filter <-> URL mapping', () => {
  it('reads defaults from an empty query string', () => {
    expect(fromMap({})).toEqual(EMPTY_FILTERS);
  });

  it('reads every filter from the query string', () => {
    const filters = fromMap({
      from: '2026-01-01',
      to: '2026-03-31',
      categoryId: 'abc',
      type: 'Expense',
      currency: 'USD',
      search: ' kira ',
      sort: 'amount',
      page: '3',
      pageSize: '25',
    });
    expect(filters).toEqual({
      from: '2026-01-01',
      to: '2026-03-31',
      categoryId: 'abc',
      type: 'Expense',
      currency: 'USD',
      search: 'kira',
      sort: 'amount',
      page: 3,
      pageSize: 25,
    });
  });

  it('falls back to defaults for hand-edited garbage', () => {
    const filters = fromMap({
      from: '01.01.2026',
      type: 'Other',
      currency: 'GBP',
      sort: 'description',
      page: '-2',
      pageSize: '7',
    });
    expect(filters).toEqual(EMPTY_FILTERS);
    expect(fromMap({ page: '1.5' }).page).toBe(1);
    expect(fromMap({ page: 'abc' }).page).toBe(1);
  });

  it('writes only non-default values to the URL', () => {
    expect(filtersToParams(EMPTY_FILTERS)).toEqual({});
    expect(
      filtersToParams({ ...EMPTY_FILTERS, type: 'Income', sort: 'date', page: 2, pageSize: 100, search: 'x' }),
    ).toEqual({ type: 'Income', sort: 'date', page: '2', pageSize: '100', search: 'x' });
  });

  it('round-trips through the URL', () => {
    const filters = { ...EMPTY_FILTERS, from: '2026-02-01', currency: 'EUR' as const, page: 4, sort: '-amount' as const };
    expect(fromMap(filtersToParams(filters) as Record<string, string>)).toEqual(filters);
  });

  it('builds an explicit API query and leaves empty filters out', () => {
    expect(filtersToQuery({ ...EMPTY_FILTERS, search: 'kira' })).toEqual({
      from: undefined,
      to: undefined,
      categoryId: undefined,
      type: undefined,
      currency: undefined,
      search: 'kira',
      sort: '-date',
      page: 1,
      pageSize: DEFAULT_PAGE_SIZE,
    });
  });

  it('a filter change resets to page 1, an explicit page change keeps it', () => {
    const on3 = { ...EMPTY_FILTERS, page: 3 };
    expect(withChange(on3, { type: 'Income' }).page).toBe(1);
    expect(withChange(on3, { pageSize: 25 }).page).toBe(1);
    expect(withChange(on3, { page: 4 }).page).toBe(4);
  });

  it('detects active filters but not sort or paging', () => {
    expect(hasActiveFilters({ ...EMPTY_FILTERS, sort: 'amount', pageSize: 100 })).toBe(false);
    expect(hasActiveFilters({ ...EMPTY_FILTERS, search: 'a' })).toBe(true);
  });
});

describe('sorting', () => {
  it('first click is descending, next flips, other column starts descending', () => {
    expect(nextSort('-date', 'date')).toBe('date');
    expect(nextSort('date', 'date')).toBe('-date');
    expect(nextSort('-date', 'amount')).toBe('-amount');
    expect(nextSort('-amount', 'amount')).toBe('amount');
  });

  it('reports aria-sort per column', () => {
    expect(sortDirection('-date', 'date')).toBe('descending');
    expect(sortDirection('amount', 'amount')).toBe('ascending');
    expect(sortDirection('-date', 'amount')).toBe('none');
  });
});

describe('pagination math', () => {
  it('counts pages, at least one', () => {
    expect(totalPages(0, 50)).toBe(1);
    expect(totalPages(50, 50)).toBe(1);
    expect(totalPages(51, 50)).toBe(2);
    expect(totalPages(101, 25)).toBe(5);
  });

  it('computes the visible row range', () => {
    expect(pageRange(1, 50, 50)).toEqual({ first: 1, last: 50 });
    expect(pageRange(3, 25, 25)).toEqual({ first: 51, last: 75 });
    expect(pageRange(2, 50, 7)).toEqual({ first: 51, last: 57 });
    expect(pageRange(1, 50, 0)).toEqual({ first: 0, last: 0 });
  });
});

describe('formatting', () => {
  const squash = (text: string) => text.replace(/\s/g, '');

  it('formats money in tr-TR with the currency symbol', () => {
    expect(squash(formatMoney(1234.5, 'TRY'))).toBe('₺1.234,50');
    expect(squash(formatMoney(99, 'USD'))).toContain('99,00');
    expect(squash(formatMoney(1000000, 'EUR'))).toBe('€1.000.000,00');
  });

  it('formats dates day-first without time zone shift', () => {
    expect(formatShortDate('2026-03-01')).toBe('01.03.2026');
  });
});
