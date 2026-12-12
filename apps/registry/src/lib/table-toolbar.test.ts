import { describe, expect, it } from 'vitest';
import {
  checkRange,
  clearedRange,
  cursorPageState,
  deriveFilterChips,
  facetOptionsFor,
  groupFilteredRows,
  isInRange,
  normalizeRangeText,
  offsetPageState,
  type RangeApplied,
  type ToolbarFilterEntry,
} from '#blocks/table-toolbar-helpers.js';
import { sumDecimalText, type DataTableSubtotal } from '#blocks/table-helpers.js';

// Expected values come from the plan: money is exact decimal text (plan
// section 5, column kinds), the range popover applies only when the user
// chooses Apply and refuses a min above its max, bounds are inclusive, and
// the grouped view covers every filtered row, not one page of them.

interface Expense {
  id: string;
  category: string;
  amount: string;
}

const expenses: Expense[] = [
  { id: 'e1', category: 'Travel', amount: '0.1' },
  { id: 'e2', category: 'Travel', amount: '0.2' },
  { id: 'e3', category: 'Meals', amount: '12.50' },
  { id: 'e4', category: 'Software', amount: '-3.00' },
];

const amountSubtotal: DataTableSubtotal<Expense> = {
  value: (row) => row.amount,
  format: (total) => total,
};

describe('normalizeRangeText', () => {
  it('reads a comma decimal and a dot thousands separator as one exact decimal', () => {
    expect(normalizeRangeText('1.000,50')).toBe('1000.50');
    expect(normalizeRangeText('12,5')).toBe('12.5');
  });

  it('returns an empty string for an empty bound and null for text that is not an exact decimal', () => {
    expect(normalizeRangeText('   ')).toBe('');
    expect(normalizeRangeText('12a')).toBeNull();
  });
});

describe('checkRange', () => {
  it('applies a min below its max as the inclusive bounds', () => {
    expect(checkRange('100', '1000')).toEqual({
      problem: null,
      range: { min: '100', max: '1000' },
    });
  });

  it('refuses a min above its max, so nothing matches no row by mistake', () => {
    expect(checkRange('1000', '100')).toEqual({ problem: 'min-above-max', range: null });
  });

  it('applies a min equal to its max, because the bounds are inclusive', () => {
    expect(checkRange('100', '100')).toEqual({
      problem: null,
      range: { min: '100', max: '100' },
    });
  });

  it('applies two empty bounds as an open range', () => {
    expect(checkRange('', '')).toEqual({ problem: null, range: { min: null, max: null } });
  });

  it('reports the bound that is not an exact decimal', () => {
    expect(checkRange('12,5', 'abc')).toEqual({ problem: 'invalid-max', range: null });
    expect(checkRange('x', '10')).toEqual({ problem: 'invalid-min', range: null });
  });

  it('compares money bounds exactly, where float arithmetic would call them equal', () => {
    // 9007199254740993 is one above 9007199254740992; as floats both are 9007199254740992.
    expect(checkRange('9007199254740993', '9007199254740992')).toEqual({
      problem: 'min-above-max',
      range: null,
    });
  });
});

describe('isInRange', () => {
  const range: RangeApplied = { min: '0.1', max: '0.3' };

  it('passes a value inside the bounds and a value equal to a bound', () => {
    expect(isInRange('0.2', range)).toBe(true);
    expect(isInRange('0.3', range)).toBe(true);
  });

  it('refuses a value above the max, even by one unit in the last place', () => {
    expect(isInRange('0.31', range)).toBe(false);
    expect(isInRange('9007199254740993', { min: null, max: '9007199254740992' })).toBe(false);
  });

  it('passes every row when both bounds are open, and refuses a missing value when a bound is set', () => {
    expect(isInRange(null, clearedRange())).toBe(true);
    expect(isInRange(null, range)).toBe(false);
  });
});

describe('deriveFilterChips', () => {
  it('derives no chips from an empty filter set', () => {
    expect(deriveFilterChips([])).toEqual([]);
  });

  it('shows one chip per selected facet value and hides the facets named as hidden', () => {
    const entries: ToolbarFilterEntry[] = [
      { kind: 'facet', facetId: 'status', values: ['Approved', 'Pending'] },
      { kind: 'facet', facetId: 'stage', values: ['open'] },
    ];
    const chips = deriveFilterChips(entries, ['stage']);
    expect(chips.map((chip) => chip.value)).toEqual(['Approved', 'Pending']);
    expect(chips.every((chip) => chip.facetId === 'status')).toBe(true);
  });

  it('shows no chip for a blank search, and one chip for a search with text', () => {
    expect(deriveFilterChips([{ kind: 'search', value: '   ' }])).toEqual([]);
    expect(deriveFilterChips([{ kind: 'search', value: 'hotel' }])).toEqual([
      { id: 'search', kind: 'search', value: 'hotel' },
    ]);
  });

  it('shows one range chip for a range with a bound, and none for an open range', () => {
    expect(deriveFilterChips([{ kind: 'range', range: clearedRange() }])).toEqual([]);
    const chips = deriveFilterChips([{ kind: 'range', range: { min: '100', max: null } }]);
    expect(chips).toHaveLength(1);
    expect(chips[0]?.range).toEqual({ min: '100', max: null });
  });
});

describe('groupFilteredRows', () => {
  it('covers every filtered row across all pages, so the group counts add to the filtered total', () => {
    const groups = groupFilteredRows(expenses, (row) => row.category);
    const total = groups.reduce((sum, group) => sum + group.rows.length, 0);
    expect(total).toBe(expenses.length);
  });

  it('sums each group subtotal exactly, where float addition gives 0.30000000000000004', () => {
    const groups = groupFilteredRows(expenses, (row) => row.category, undefined, undefined, amountSubtotal);
    const travel = groups.find((group) => group.key === 'Travel');
    expect(travel?.subtotalText).toBe('0.3');
    expect(sumDecimalText(['0.1', '0.2'])).toBe('0.3');
  });

  it('forms one group of one row for a single row, with that row as its subtotal', () => {
    const groups = groupFilteredRows([expenses[2]!], (row) => row.category, undefined, undefined, amountSubtotal);
    expect(groups).toHaveLength(1);
    expect(groups[0]?.rows).toHaveLength(1);
    expect(groups[0]?.subtotalText).toBe('12.50');
  });

  it('forms no groups from an empty filtered set', () => {
    expect(groupFilteredRows<Expense>([], (row) => row.category)).toEqual([]);
  });
});

describe('offsetPageState', () => {
  it('draws one empty page for an empty result, with no rows shown', () => {
    expect(offsetPageState(0, 10, 5)).toEqual({
      pageCount: 1,
      currentPage: 0,
      from: 0,
      to: 0,
      isFirst: true,
      isLast: true,
    });
  });

  it('shows rows 21 to 24 on the last page of 24 rows at 10 per page, and clamps a page index past the end', () => {
    expect(offsetPageState(24, 10, 2)).toEqual({
      pageCount: 3,
      currentPage: 2,
      from: 21,
      to: 24,
      isFirst: false,
      isLast: true,
    });
    expect(offsetPageState(24, 10, 9).currentPage).toBe(2);
  });

  it('gives one page with one row for a single row, which is both first and last', () => {
    expect(offsetPageState(1, 10, 0)).toEqual({
      pageCount: 1,
      currentPage: 0,
      from: 1,
      to: 1,
      isFirst: true,
      isLast: true,
    });
  });
});

describe('cursorPageState', () => {
  it('offers no previous page and no next page when the server has no more rows on the first page', () => {
    expect(cursorPageState([], null)).toEqual({
      canPrevious: false,
      canNext: false,
      previousCursor: null,
    });
  });

  it('offers the next page when the server returns a next cursor, and the previous cursor from history', () => {
    expect(cursorPageState(['c1'], 'c2')).toEqual({
      canPrevious: true,
      canNext: true,
      previousCursor: 'c1',
    });
  });

  it('offers no next page on the last page, even with history behind it', () => {
    expect(cursorPageState(['c1', 'c2'], null)).toEqual({
      canPrevious: true,
      canNext: false,
      previousCursor: 'c2',
    });
  });
});

describe('facetOptionsFor', () => {
  it('gives a facet value with no matching row a count of zero', () => {
    expect(facetOptionsFor(['Approved', 'Refunded'], { Approved: 2 })).toEqual([
      { value: 'Approved', label: 'Approved', count: 2 },
      { value: 'Refunded', label: 'Refunded', count: 0 },
    ]);
  });

  it('gives no options for no values', () => {
    expect(facetOptionsFor([], { Approved: 2 })).toEqual([]);
  });
});
