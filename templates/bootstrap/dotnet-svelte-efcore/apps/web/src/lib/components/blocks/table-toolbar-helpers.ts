import {
  compareDecimalText,
  groupTableRows,
  type DataTableGroup,
  type DataTableSubtotal,
  type DecimalText,
  type FacetOption,
} from './table-helpers.js';

/**
 * The applied bounds of a range filter. A null bound is open. Bounds are
 * exact decimal text, so money ranges compare without float error.
 */
export interface RangeApplied {
  min: DecimalText | null;
  max: DecimalText | null;
}

/** Why a typed range cannot be applied, or null when it can. */
export type RangeProblem = 'invalid-min' | 'invalid-max' | 'min-above-max';

export interface RangeCheck {
  problem: RangeProblem | null;
  /** The bounds to apply, or null while the typed range has a problem. */
  range: RangeApplied | null;
}

const exactDecimalPattern = /^-?\d+(\.\d+)?$/;

/**
 * Normalize one typed bound. Spaces are dropped. A comma is the decimal
 * separator, and when both separators appear the dot groups thousands, so
 * "1.000,50" is "1000.50". Returns "" for an empty bound and null when the
 * text is not an exact decimal.
 */
export function normalizeRangeText(raw: string): DecimalText | null {
  const text = raw.trim().replace(/\s/g, '');
  if (text === '') return '';
  const decimal =
    text.includes(',') && text.includes('.')
      ? text.replace(/\./g, '').replace(',', '.')
      : text.replace(',', '.');
  return exactDecimalPattern.test(decimal) ? decimal : null;
}

/**
 * Check a typed min and max before the range is applied. Both bounds are
 * optional. A range whose min is above its max is refused, so nothing is
 * applied that matches no row.
 */
export function checkRange(minText: string, maxText: string): RangeCheck {
  const min = normalizeRangeText(minText);
  if (min === null) return { problem: 'invalid-min', range: null };
  const max = normalizeRangeText(maxText);
  if (max === null) return { problem: 'invalid-max', range: null };
  if (min !== '' && max !== '' && compareDecimalText(min, max) > 0) {
    return { problem: 'min-above-max', range: null };
  }
  return {
    problem: null,
    range: { min: min === '' ? null : min, max: max === '' ? null : max },
  };
}

/** The range with both bounds open, which clears the filter. */
export function clearedRange(): RangeApplied {
  return { min: null, max: null };
}

/**
 * Whether a row value passes the range. With both bounds open every row
 * passes. With any bound set, a row without an exact decimal value does not
 * pass. Bounds are inclusive.
 */
export function isInRange(value: DecimalText | null | undefined, range: RangeApplied): boolean {
  if (range.min === null && range.max === null) return true;
  if (value === null || value === undefined) return false;
  if (range.min !== null && compareDecimalText(value, range.min) < 0) return false;
  if (range.max !== null && compareDecimalText(value, range.max) > 0) return false;
  return true;
}

/** One applied filter, in the shape the toolbar derives its chips from. */
export interface ToolbarFilterEntry {
  kind: 'search' | 'facet' | 'range';
  facetId?: string;
  /** Search text, for search entries. */
  value?: string;
  /** Selected values, for facet entries. */
  values?: readonly string[];
  /** Applied bounds, for range entries. */
  range?: RangeApplied;
}

/** One removable chip: the entry it shows, or one value of a facet entry. */
export interface FilterChipSpec {
  id: string;
  kind: 'search' | 'facet' | 'range';
  facetId?: string;
  value?: string;
  range?: RangeApplied;
}

/**
 * Derive the removable chips for the applied filters. A search with no
 * text and a range with both bounds open show no chip. A facet shows one
 * chip per selected value. Facets named in hiddenFacetIds show no chip,
 * which keeps a view tab from repeating itself as a chip.
 */
export function deriveFilterChips(
  entries: readonly ToolbarFilterEntry[],
  hiddenFacetIds: readonly string[] = [],
): FilterChipSpec[] {
  const chips: FilterChipSpec[] = [];
  for (const entry of entries) {
    if (entry.kind === 'search') {
      if ((entry.value ?? '').trim() !== '') {
        chips.push({ id: 'search', kind: 'search', value: entry.value });
      }
    } else if (entry.kind === 'facet') {
      const facetId = entry.facetId ?? '';
      if (hiddenFacetIds.includes(facetId)) continue;
      for (const value of entry.values ?? []) {
        chips.push({ id: `facet:${facetId}:${value}`, kind: 'facet', facetId, value });
      }
    } else if (entry.range !== undefined && (entry.range.min !== null || entry.range.max !== null)) {
      chips.push({ id: 'range', kind: 'range', range: entry.range });
    }
  }
  return chips;
}

/**
 * Group every filtered row, not one page of them. A subtotal over a page is
 * not a total of the filtered rows, so the grouped view draws all groups and
 * the caller leaves paging off.
 */
export function groupFilteredRows<T>(
  filteredRows: readonly T[],
  getKey: (row: T) => string,
  getLabel?: (key: string, rows: readonly T[]) => string,
  order?: readonly string[],
  subtotal?: DataTableSubtotal<T>,
): DataTableGroup<T>[] {
  return groupTableRows(filteredRows, getKey, getLabel, order, subtotal);
}

/** Where the current page sits in an offset-paged result set. */
export interface OffsetPageState {
  pageCount: number;
  /** The requested page index, clamped into the available pages. */
  currentPage: number;
  /** The first row number on the page (1-based), or 0 with no rows. */
  from: number;
  /** The last row number on the page, or 0 with no rows. */
  to: number;
  isFirst: boolean;
  isLast: boolean;
}

/**
 * Offset paging state. An empty result still has one page. A page index
 * past the end is clamped to the last page.
 */
export function offsetPageState(
  totalCount: number,
  pageSize: number,
  pageIndex: number,
): OffsetPageState {
  const total = Math.max(0, totalCount);
  const size = pageSize > 0 ? pageSize : 1;
  const pageCount = total === 0 ? 1 : Math.ceil(total / size);
  const currentPage = Math.min(Math.max(0, pageIndex), pageCount - 1);
  return {
    pageCount,
    currentPage,
    from: total > 0 ? currentPage * size + 1 : 0,
    to: Math.min(total, (currentPage + 1) * size),
    isFirst: currentPage === 0,
    isLast: currentPage === pageCount - 1,
  };
}

/** Cursor paging state. The server returns has_more and a next cursor, with no total. */
export interface CursorPageState {
  canPrevious: boolean;
  canNext: boolean;
  /** The cursor that reaches the previous page, or null on the first page. */
  previousCursor: string | null;
}

/**
 * Cursor paging state from the cursors already passed (history, oldest
 * first) and the next cursor the server returned, or null when it has no
 * more rows.
 */
export function cursorPageState(
  history: readonly string[],
  nextCursor: string | null,
): CursorPageState {
  return {
    canPrevious: history.length > 0,
    canNext: nextCursor !== null,
    previousCursor: history.length > 0 ? history[history.length - 1] ?? null : null,
  };
}

/**
 * Facet options with their counts. A value with no matching row gets a
 * count of 0, not a missing count.
 */
export function facetOptionsFor(
  values: readonly string[],
  counts: Readonly<Record<string, number>>,
): FacetOption[] {
  return values.map((value) => ({ value, label: value, count: counts[value] ?? 0 }));
}
