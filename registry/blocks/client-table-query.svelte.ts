import { SvelteSet } from 'svelte/reactivity';
import {
  computeSummaryCells,
  groupTableRows,
  sortTableRows,
  type DataTableColumn,
  type DataTableDensity,
  type DataTableSortState,
} from './table-helpers.js';

/** One facet filter definition: the values a row carries for a facet id. */
export interface ClientTableFacetDefinition<T> {
  id: string;
  /**
   * The facet values carried by one row: normally one value, or several
   * for multi-valued facets. When omitted, the facet reads the column
   * with the same id.
   */
  values?: (row: T) => string | readonly string[] | null | undefined;
}

/** One active filter of a client table query, as shown in a filter chip. */
export interface ClientTableActiveFilter {
  /** Stable id of the filter entry, unique per kind and facet. */
  id: string;
  kind: 'search' | 'facet' | 'range';
  /** Facet id for facet entries. */
  facetId?: string;
  /** Search text for search entries. */
  value?: string;
  /** Selected values for facet entries. */
  values?: readonly string[];
  /** Lower bound for range entries. */
  min?: number | null;
  /** Upper bound for range entries. */
  max?: number | null;
}

export interface ClientTableQueryOptions<T> {
  /**
   * The bounded in-memory rows to query. Pass a getter that reads reactive
   * state so the query recomputes when the underlying rows change. This
   * helper is only for datasets already held in memory; it never pages a
   * server result set.
   */
  rows: readonly T[] | (() => readonly T[]);
  /** Table columns used for sorting, searching, and summaries. */
  columns?: readonly DataTableColumn<T>[] | (() => readonly DataTableColumn<T>[]);
  /**
   * The text fields searched for each row. Defaults to each column sort
   * value, falling back to the row field named by the column id.
   */
  searchText?: (row: T) => string | readonly (string | number | null | undefined)[];
  /** Facet filter definitions. */
  facets?: readonly ClientTableFacetDefinition<T>[];
  /** Alias for facets. */
  facetDefinitions?: readonly ClientTableFacetDefinition<T>[];
  /**
   * The numeric value filtered by rangeMin and rangeMax. Range bounds
   * apply only when this extractor is given; rows without a numeric
   * value are excluded while any bound is set.
   */
  rangeValue?: (row: T) => number | null | undefined;
  /** Initial grouping extractor. Null means no grouping. */
  groupBy?: ((row: T) => string) | null;
  /** Formats a group label from its key and rows. Defaults to the key. */
  groupLabel?: (key: string, rows: readonly T[]) => string;
  /** Explicit group key order. Unlisted keys follow in appearance order. */
  groupOrder?: readonly string[];
  /** Per-group subtotal reducer for the groups derived value. */
  groupSubtotal?: { value: (row: T) => number; format: (total: number) => string };
  sorting?: readonly DataTableSortState[];
  pageSize?: number;
  pageIndex?: number;
  density?: DataTableDensity;
  /** Initially hidden column ids. Defaults to columns marked defaultHidden. */
  hiddenColumnIds?: readonly string[];
  search?: string;
  /** Initially selected facet values by facet id. */
  initialFacets?: Record<string, readonly string[]>;
  rangeMin?: number | null;
  rangeMax?: number | null;
}

function readRowField(row: unknown, id: string): unknown {
  if (row === null || row === undefined) return undefined;
  if (typeof row !== 'object' && typeof row !== 'function') return undefined;
  return Reflect.get(row, id);
}

function defaultFieldValue<T>(row: T, id: string): string | number | null | undefined {
  const value: unknown = readRowField(row, id);
  if (typeof value === 'string' || typeof value === 'number') return value;
  return null;
}

function toSearchTexts(
  value: string | readonly (string | number | null | undefined)[],
): string[] {
  const list = typeof value === 'string' ? [value] : value;
  const texts: string[] = [];
  for (const entry of list) {
    if (entry === null || entry === undefined) continue;
    texts.push(String(entry));
  }
  return texts;
}

/**
 * Rune-backed query state for one bounded in-memory dataset: search,
 * facet selections, a numeric range, sorting, grouping, paging, hidden
 * columns, and density, with every derived row set computed from the
 * helpers in table-helpers.ts. Create it with createClientTableQuery.
 * Server-paged datasets do not belong here; their server owns filtering
 * and paging while this helper owns only what the client already holds.
 */
export class ClientTableQuery<T> {
  /** Case-insensitive search text matched against each row search fields. */
  search = $state('');
  /** Selected values by facet id. An empty selection filters nothing. */
  facets = $state<Record<string, string[]>>({});
  /** Inclusive lower range bound, or null for no lower bound. */
  rangeMin = $state<number | null>(null);
  /** Inclusive upper range bound, or null for no upper bound. */
  rangeMax = $state<number | null>(null);
  /** Active sort keys in priority order. */
  sorting = $state<DataTableSortState[]>([]);
  /** Grouping extractor over the sorted rows, or null for a flat list. */
  groupBy = $state<((row: T) => string) | null>(null);
  /** Zero-based index of the current page as last set by the consumer. */
  pageIndex = $state(0);
  /** Rows per page. */
  pageSize = $state(25);
  /** Ids of columns the consumer currently hides. */
  hiddenColumnIds = $state<string[]>([]);
  /** Table density passed through to the table block. */
  density = $state<DataTableDensity>('default');

  private resolveRows: () => readonly T[] = () => [];
  private resolveColumns: () => readonly DataTableColumn<T>[] = () => [];
  private facetDefinitions: readonly ClientTableFacetDefinition<T>[] = [];
  private searchTextFn:
    | ((row: T) => string | readonly (string | number | null | undefined)[])
    | undefined = undefined;
  private rangeValueFn: ((row: T) => number | null | undefined) | undefined = undefined;
  private groupLabelFn: ((key: string, rows: readonly T[]) => string) | undefined = undefined;
  private groupOrder: readonly string[] | undefined = undefined;
  private groupSubtotal:
    | { value: (row: T) => number; format: (total: number) => string }
    | undefined = undefined;

  /** Rows passing search, facets, and range, in input order. */
  filteredRows = $derived.by(() => this.computeFilteredRows(null));

  /** Filtered rows sorted by the active sort keys. */
  sortedRows = $derived(
    sortTableRows(this.filteredRows, this.resolveColumns(), this.sorting),
  );

  /** Number of filtered rows across all pages. */
  totalCount = $derived(this.filteredRows.length);

  /**
   * Number of pages at the current page size. At least one page even when
   * no rows match, matching PaginationBar.
   */
  pageCount = $derived(Math.max(1, Math.ceil(this.totalCount / this.safePageSize())));

  /**
   * pageIndex clamped into the available pages, so a filter change that
   * shrinks the result set never points past the last page. Bind paging
   * controls to this value; write page changes back through pageIndex.
   */
  currentPageIndex = $derived.by(() => {
    const last = Math.max(0, this.pageCount - 1);
    return Math.min(Math.max(0, Math.floor(this.pageIndex) || 0), last);
  });

  /** The current page of the sorted rows. */
  pagedRows = $derived.by(() => {
    const size = this.safePageSize();
    const start = this.currentPageIndex * size;
    return this.sortedRows.slice(start, start + size);
  });

  /**
   * Filtered rows grouped by groupBy, or undefined while no grouping is
   * set. Groups cover every filtered row, not only the current page, so a
   * grouped view normally leaves paging off.
   */
  groups = $derived.by(() =>
    this.groupBy === null
      ? undefined
      : groupTableRows(
          this.sortedRows,
          this.groupBy,
          this.groupLabelFn,
          this.groupOrder,
          this.groupSubtotal,
        ),
  );

  /** Summary cells over every filtered row, across all pages. */
  summaryCells = $derived(
    computeSummaryCells(this.filteredRows, this.resolveColumns()),
  );

  /** One entry per active filter, ready to render as removable chips. */
  activeFilters = $derived.by((): ClientTableActiveFilter[] => {
    const filters: ClientTableActiveFilter[] = [];
    if (this.search.trim() !== '') {
      filters.push({ id: 'search', kind: 'search', value: this.search });
    }
    for (const [facetId, values] of Object.entries(this.facets)) {
      if (values.length > 0) {
        filters.push({
          id: `facet:${facetId}`,
          kind: 'facet',
          facetId,
          values: [...values],
        });
      }
    }
    if (
      this.rangeValueFn !== undefined &&
      (this.rangeMin !== null || this.rangeMax !== null)
    ) {
      filters.push({
        id: 'range',
        kind: 'range',
        min: this.rangeMin,
        max: this.rangeMax,
      });
    }
    return filters;
  });

  constructor(options: ClientTableQueryOptions<T>) {
    if (typeof options.rows === 'function') {
      const rowsGetter: () => readonly T[] = options.rows;
      this.resolveRows = rowsGetter;
    } else {
      const rowsValue: readonly T[] = options.rows;
      this.resolveRows = () => rowsValue;
    }
    const columnsOption = options.columns ?? [];
    if (typeof columnsOption === 'function') {
      const columnsGetter: () => readonly DataTableColumn<T>[] = columnsOption;
      this.resolveColumns = columnsGetter;
    } else {
      const columnsValue: readonly DataTableColumn<T>[] = columnsOption;
      this.resolveColumns = () => columnsValue;
    }
    this.facetDefinitions = options.facetDefinitions ?? options.facets ?? [];
    this.searchTextFn = options.searchText;
    this.rangeValueFn = options.rangeValue;
    this.groupLabelFn = options.groupLabel;
    this.groupOrder = options.groupOrder;
    this.groupSubtotal = options.groupSubtotal;

    this.search = options.search ?? '';
    if (options.initialFacets !== undefined) {
      const initial: Record<string, string[]> = {};
      for (const [facetId, values] of Object.entries(options.initialFacets)) {
        initial[facetId] = [...values];
      }
      this.facets = initial;
    }
    this.rangeMin = options.rangeMin ?? null;
    this.rangeMax = options.rangeMax ?? null;
    this.sorting = options.sorting !== undefined ? [...options.sorting] : [];
    this.groupBy = options.groupBy ?? null;
    this.pageIndex = options.pageIndex ?? 0;
    this.pageSize = options.pageSize ?? 25;
    this.density = options.density ?? 'default';
    this.hiddenColumnIds =
      options.hiddenColumnIds !== undefined
        ? [...options.hiddenColumnIds]
        : this.resolveColumns()
            .filter((column) => column.defaultHidden === true)
            .map((column) => column.id);
  }

  /**
   * Value counts for one facet over the rows matching every other active
   * filter, so each facet shows what selecting its values would yield.
   * An unknown facet id (no definition and no matching column) counts
   * nothing and returns an empty record.
   */
  facetCounts(facetId: string): Record<string, number> {
    const counts: Record<string, number> = {};
    if (!this.hasFacet(facetId)) return counts;
    for (const row of this.computeFilteredRows(facetId)) {
      for (const value of new SvelteSet(this.rowFacetValues(facetId, row))) {
        counts[value] = (counts[value] ?? 0) + 1;
      }
    }
    return counts;
  }

  /** Hide a column, or show it again when it is already hidden. */
  toggleHiddenColumn(id: string): void {
    this.hiddenColumnIds = this.hiddenColumnIds.includes(id)
      ? this.hiddenColumnIds.filter((hidden) => hidden !== id)
      : [...this.hiddenColumnIds, id];
  }

  /**
   * Clear the search text, facet selections, and range bounds, and return
   * to the first page. Sorting, grouping, hidden columns, and density are
   * view settings and stay as the consumer set them.
   */
  resetAll(): void {
    this.search = '';
    this.facets = {};
    this.rangeMin = null;
    this.rangeMax = null;
    this.pageIndex = 0;
  }

  private safePageSize(): number {
    const size = Math.floor(this.pageSize);
    return Number.isFinite(size) && size > 0 ? size : 1;
  }

  private hasFacet(facetId: string): boolean {
    if (this.facetDefinitions.some((definition) => definition.id === facetId)) return true;
    return this.resolveColumns().some((column) => column.id === facetId);
  }

  private rowSearchTexts(row: T): string[] {
    if (this.searchTextFn !== undefined) return toSearchTexts(this.searchTextFn(row));
    const columns = this.resolveColumns();
    if (columns.length === 0) {
      if (row === null || typeof row !== 'object') return [];
      const texts: string[] = [];
      for (const value of Object.values(row)) {
        if (typeof value === 'string' || typeof value === 'number') texts.push(String(value));
      }
      return texts;
    }
    return columns.map((column) => {
      if (column.sortValue !== undefined) return String(column.sortValue(row));
      if (column.accessor !== undefined) {
        const value = column.accessor(row);
        return value === null || value === undefined ? '' : String(value);
      }
      const value = defaultFieldValue(row, column.id);
      return value === null || value === undefined ? '' : String(value);
    });
  }

  private rowFacetValues(facetId: string, row: T): string[] {
    const definition = this.facetDefinitions.find((candidate) => candidate.id === facetId);
    let raw: string | readonly string[] | null | undefined;
    if (definition?.values !== undefined) {
      raw = definition.values(row);
    } else {
      const column = this.resolveColumns().find((candidate) => candidate.id === facetId);
      if (column === undefined) return [];
      if (column.sortValue !== undefined) raw = String(column.sortValue(row));
      else if (column.accessor !== undefined) {
        const value = column.accessor(row);
        raw = value === null || value === undefined ? null : String(value);
      } else {
        const value = defaultFieldValue(row, column.id);
        raw = value === null || value === undefined ? null : String(value);
      }
    }
    if (raw === null || raw === undefined) return [];
    return typeof raw === 'string' ? [raw] : [...raw];
  }

  private computeFilteredRows(excludeFacetId: string | null): readonly T[] {
    const source = this.resolveRows();
    const needle = this.search.trim().toLowerCase();
    const rangeActive =
      this.rangeValueFn !== undefined &&
      (this.rangeMin !== null || this.rangeMax !== null);
    const activeFacets = Object.entries(this.facets).filter(
      ([facetId, values]) => facetId !== excludeFacetId && values.length > 0,
    );
    if (needle === '' && !rangeActive && activeFacets.length === 0) return source;
    const rangeMin = this.rangeMin;
    const rangeMax = this.rangeMax;
    const rangeValueFn = this.rangeValueFn;
    return source.filter((row) => {
      if (needle !== '') {
        const matched = this.rowSearchTexts(row).some((text) =>
          text.toLowerCase().includes(needle),
        );
        if (!matched) return false;
      }
      for (const [facetId, values] of activeFacets) {
        const rowValues = this.rowFacetValues(facetId, row);
        if (!rowValues.some((value) => values.includes(value))) return false;
      }
      if (rangeActive && rangeValueFn !== undefined) {
        const value = rangeValueFn(row);
        if (value === null || value === undefined || Number.isNaN(value)) return false;
        if (rangeMin !== null && value < rangeMin) return false;
        if (rangeMax !== null && value > rangeMax) return false;
      }
      return true;
    });
  }
}

/**
 * Create a rune-backed client table query for one bounded in-memory
 * dataset. The returned object is reactive: assigning to its state fields
 * (search, facets, rangeMin, rangeMax, sorting, groupBy, pageIndex,
 * pageSize, hiddenColumnIds, density) recomputes the derived row sets.
 */
export function createClientTableQuery<T>(
  options: ClientTableQueryOptions<T>,
): ClientTableQuery<T> {
  return new ClientTableQuery<T>(options);
}
