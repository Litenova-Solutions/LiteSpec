import type { Component, Snippet } from 'svelte';

/**
 * Ledger rows sit on the page surface between hairlines; framed rows sit
 * in a bordered panel; plain rows sit on the page with no framing.
 */
export type DataTableSurface = 'ledger' | 'framed' | 'plain';

/** Compact density tightens row padding; comfortable density loosens it. */
export type DataTableDensity = 'compact' | 'default' | 'comfortable';

/**
 * How eagerly a column shows as the container grows: primary columns always
 * show, secondary columns show from the medium container size, and optional
 * columns show only in very wide containers.
 */
export type DataTableColumnPriority = 'primary' | 'secondary' | 'optional';

/**
 * The kind of a column, taken from the type of the record field it shows.
 * The kind fixes alignment, numerals, truncation, sort and totals. Money
 * and quantity columns are right-aligned and summed exactly; date, date-time,
 * status and id columns never truncate.
 */
export const dataTableColumnKinds = [
  'money',
  'quantity',
  'date',
  'date-time',
  'status',
  'id',
  'text',
] as const;

export type DataTableColumnKind = (typeof dataTableColumnKinds)[number];

/**
 * An exact decimal number written as text: an optional minus sign, one or
 * more integer digits, and an optional fraction. Examples: "30", "-12.50",
 * "0.10". Money and quantity values use this form so sums stay exact; a
 * JavaScript number is never summed as money.
 */
export type DecimalText = string;

export type SortDirection = 'asc' | 'desc';

/** One active sort key of a data table, in priority order. */
export interface DataTableSortState {
  id: string;
  desc: boolean;
}

/**
 * The subtotal of one group of rows: an exact decimal value per row and a
 * formatter for the exact total.
 */
export interface DataTableSubtotal<T> {
  value: (row: T) => DecimalText;
  format: (total: DecimalText) => string;
}

/** One data column of a block data table. */
export interface DataTableColumn<T> {
  id: string;
  header: string;
  /** The kind of the shown field. Decides alignment, numerals, truncation, sort and totals. */
  kind: DataTableColumnKind;
  accessor?: (row: T) => string | number | null | undefined;
  sortable?: boolean;
  sortValue?: (row: T) => string | number;
  /** Draws the cell. Receives the row and the column id, so one snippet can draw several columns. */
  cell?: Snippet<[T, string]>;
  headerClass?: string;
  cellClass?: string;
  /** Container-size visibility tier. Defaults to primary. */
  priority?: DataTableColumnPriority;
  /** Whether the column may be hidden through a column chooser. Defaults to true. */
  hideable?: boolean | undefined;
  /** Whether the column starts hidden. Defaults to false. */
  defaultHidden?: boolean | undefined;
  /**
   * Whether long plain text truncates to one line with a title. Applies
   * only to text columns, which truncate by default. Ignored when wrap is
   * true.
   */
  truncate?: boolean;
  /**
   * Whether long plain text wraps onto multiple lines instead of
   * truncating. Applies only to text columns. Wins over truncate.
   */
  wrap?: boolean;
  /**
   * The exact decimal contribution of a row to the column total. Read only
   * for money and quantity columns; other kinds produce no total.
   */
  summaryValue?: (row: T) => DecimalText;
  /** Formats the exact total for display. Defaults to the total's decimal text. */
  summaryFormat?: (total: DecimalText) => string;
}

/**
 * One action offered for a table row. When a table shows up to two actions
 * inline, an action with an icon shows as an icon button named by its label,
 * and an action without one shows as a labelled button.
 */
export interface DataTableRowAction {
  label: string;
  icon?: Component;
  href?: string;
  onSelect?: () => void;
  destructive?: boolean;
  disabled?: boolean;
}

/** One contiguous group of table rows sharing a group key. */
export interface DataTableGroup<T> {
  key: string;
  label: string;
  rows: readonly T[];
  subtotalText?: string;
}

/** One rendered summary cell of a table footer. */
export interface DataTableSummaryCell {
  columnId: string;
  text: string;
}

/** One named data series of a block chart. */
export interface ChartSeries {
  key: string;
  label: string;
  colorVar?: string;
}

/** One tab of a block filter bar. */
export interface FilterTab {
  value: string;
  label: string;
  count?: number;
  /** Pre-formatted count text for the tab badge. */
  countText?: string;
}

/** One selectable option of a facet filter. */
export interface FacetOption {
  value: string;
  label: string;
  count?: number;
}

/** One named range shortcut of a range filter. */
export interface RangePreset {
  label: string;
  min?: number;
  max?: number;
}

/** One CSV column: a header and the value extractor for each row. */
export interface CsvColumnSpec<T> {
  header: string;
  value: (row: T) => string | number | null | undefined;
}

/**
 * Render a cell value as text. Missing values render as an empty string,
 * never as 'undefined' or 'null'.
 */
export function formatCellText(value: string | number | null | undefined): string {
  if (value === null || value === undefined) return '';
  return String(value);
}

/** Whether a column kind is summed into totals: money and quantity only. */
export function isSummableColumnKind(kind: DataTableColumnKind): boolean {
  return kind === 'money' || kind === 'quantity';
}

/**
 * Cell and header classes for a column kind. Money and quantity are
 * right-aligned with tabular numerals and never wrap; date, date-time and
 * id use tabular numerals and never wrap; status never wraps; text keeps
 * the default alignment.
 */
export function columnKindCellClass(kind: DataTableColumnKind): string {
  if (isSummableColumnKind(kind)) return 'text-end tabular-nums whitespace-nowrap pe-5';
  if (kind === 'date' || kind === 'date-time' || kind === 'id') {
    return 'tabular-nums whitespace-nowrap';
  }
  if (kind === 'status') return 'whitespace-nowrap';
  return '';
}

/**
 * Whether a column truncates long text to one line. Only text columns
 * truncate, and they do by default. A column that declares wrap never
 * truncates, and a column that declares truncate false does not truncate.
 */
export function columnTruncates(column: Pick<DataTableColumn<unknown>, 'kind' | 'truncate' | 'wrap'>): boolean {
  return column.kind === 'text' && column.wrap !== true && column.truncate !== false;
}

/**
 * Container-size visibility class for a column priority. Primary columns
 * always show; secondary columns show from the medium container size;
 * optional columns show only in very wide containers.
 */
export function columnPriorityClass(priority?: DataTableColumnPriority): string {
  if (priority === 'secondary') return 'hidden @md:table-cell';
  if (priority === 'optional') return 'hidden @3xl:table-cell';
  return '';
}

/**
 * Ids of columns that start hidden: declared defaultHidden and allowed to
 * be hidden. A column declared not hideable never starts hidden. Columns
 * appear in declaration order, each id once. No columns means no ids.
 */
export function defaultHiddenColumnIds<T>(columns: readonly DataTableColumn<T>[]): string[] {
  const ids: string[] = [];
  const seen = new Set<string>();
  for (const column of columns) {
    if (column.defaultHidden === true && column.hideable !== false && !seen.has(column.id)) {
      seen.add(column.id);
      ids.push(column.id);
    }
  }
  return ids;
}

/**
 * Hidden column ids after toggling one column: a hidden column becomes
 * visible and a visible column becomes hidden. The result holds each id
 * once, in first-appearance order, and never mutates the input. Hiding is
 * refused, leaving the cleaned current ids unchanged, when the column is
 * unknown, when the column declares hideable false, or when hiding it
 * would leave no visible column. Showing a hidden column is always
 * allowed for a known column, and a column that declares hideable false
 * counts as visible even when a stale hidden list names it.
 */
export function toggleHiddenColumn<T>(
  current: readonly string[],
  columnId: string,
  columns: readonly DataTableColumn<T>[],
): string[] {
  const cleaned = [...new Set(current)];
  const column = columns.find((candidate) => candidate.id === columnId);
  if (column === undefined) return cleaned;
  if (cleaned.includes(columnId)) {
    return cleaned.filter((id) => id !== columnId);
  }
  if (column.hideable === false) return cleaned;
  const hidden = new Set(cleaned);
  const uniqueColumns: DataTableColumn<T>[] = [];
  const seen = new Set<string>();
  for (const candidate of columns) {
    if (!seen.has(candidate.id)) {
      seen.add(candidate.id);
      uniqueColumns.push(candidate);
    }
  }
  const visibleCount = uniqueColumns.filter(
    (candidate) => candidate.hideable === false || !hidden.has(candidate.id),
  ).length;
  if (visibleCount <= 1) return cleaned;
  return [...cleaned, columnId];
}

function isMissingValue(value: string | number | null | undefined): boolean {
  return value === null || value === undefined || (typeof value === 'number' && Number.isNaN(value));
}

const DECIMAL_TEXT_PATTERN = /^(-?)(\d+)(?:\.(\d+))?$/;

interface DecimalParts {
  negative: boolean;
  digits: bigint;
  scale: number;
}

function isDecimalText(value: unknown): value is DecimalText {
  return typeof value === 'string' && DECIMAL_TEXT_PATTERN.test(value);
}

function parseDecimalText(text: DecimalText): DecimalParts {
  const match = DECIMAL_TEXT_PATTERN.exec(text);
  if (match === null) {
    throw new RangeError(`Not an exact decimal text: ${text}`);
  }
  const [, sign = '', integerPart = '0', fractionPart = ''] = match;
  return {
    negative: sign === '-',
    digits: BigInt(integerPart + fractionPart),
    scale: fractionPart.length,
  };
}

/**
 * Sum exact decimal texts without floating point. The result keeps the
 * largest fraction length among the inputs, so "30" plus "10.5" is "40.5"
 * and "0.10" plus "0.20" is "0.30". No values sum to "0". A value that is
 * not an exact decimal text throws a RangeError rather than summing to a
 * wrong total.
 */
export function sumDecimalText(values: readonly DecimalText[]): DecimalText {
  const parts = values.map(parseDecimalText);
  const scale = parts.reduce((largest, part) => Math.max(largest, part.scale), 0);
  let total = 0n;
  for (const part of parts) {
    const scaled = part.digits * 10n ** BigInt(scale - part.scale);
    total += part.negative ? -scaled : scaled;
  }
  const negative = total < 0n;
  const magnitude = (negative ? -total : total).toString().padStart(scale + 1, '0');
  const integerPart = magnitude.slice(0, magnitude.length - scale);
  const fractionPart = magnitude.slice(magnitude.length - scale);
  const text = scale > 0 ? `${integerPart}.${fractionPart}` : integerPart;
  return negative ? `-${text}` : text;
}

/**
 * Compare two exact decimal texts for ascending order by value, so "9.50"
 * sorts before "10.00". Equal values compare as 0 even when their written
 * forms differ, so "2" and "2.0" compare equal. Both arguments must be
 * exact decimal texts; anything else throws a RangeError.
 */
export function compareDecimalText(a: DecimalText, b: DecimalText): number {
  const left = parseDecimalText(a);
  const right = parseDecimalText(b);
  const scale = Math.max(left.scale, right.scale);
  const leftValue = (left.negative ? -left.digits : left.digits) * 10n ** BigInt(scale - left.scale);
  const rightValue = (right.negative ? -right.digits : right.digits) * 10n ** BigInt(scale - right.scale);
  if (leftValue === rightValue) return 0;
  return leftValue < rightValue ? -1 : 1;
}

/** Locale-aware text comparison with natural numeric order. */
const tableValueCollator = new Intl.Collator(undefined, {
  numeric: true,
  sensitivity: 'base',
});

/**
 * Compare two cell values for ascending order. Missing values (null,
 * undefined, NaN) compare equal to each other and sort after every present
 * value. Two numbers compare numerically; anything else compares as
 * locale-collated text with natural numeric order.
 */
export function compareTableValues(
  a: string | number | null | undefined,
  b: string | number | null | undefined,
): number {
  const aMissing = isMissingValue(a);
  const bMissing = isMissingValue(b);
  if (aMissing && bMissing) return 0;
  if (aMissing) return 1;
  if (bMissing) return -1;
  if (typeof a === 'number' && typeof b === 'number') {
    if (a === b) return 0;
    return a < b ? -1 : 1;
  }
  return tableValueCollator.compare(String(a), String(b));
}

/**
 * Compare two values of a column for ascending order. Money and quantity
 * values that are both exact decimal texts compare by exact value; every
 * other pair compares as compareTableValues does.
 */
function compareColumnValues(
  kind: DataTableColumnKind,
  a: string | number | null | undefined,
  b: string | number | null | undefined,
): number {
  if (isSummableColumnKind(kind) && isDecimalText(a) && isDecimalText(b)) {
    return compareDecimalText(a, b);
  }
  return compareTableValues(a, b);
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

/**
 * The value a column sorts by: its explicit sortValue when present, else
 * its accessor, else the row field named by the column id.
 */
function columnSortValue<T>(
  row: T,
  column: DataTableColumn<T>,
): string | number | null | undefined {
  if (column.sortValue !== undefined) return column.sortValue(row);
  if (column.accessor !== undefined) return column.accessor(row);
  return defaultFieldValue(row, column.id);
}

/**
 * Sort rows by the given sort keys in order. The sort is stable and never
 * mutates the input. Sort keys naming an unknown column, or a column
 * declared not sortable, are ignored. Missing values sort last in both
 * directions. Money and quantity columns sort by exact decimal value. With
 * no effective sort key the rows keep their input order.
 */
export function sortTableRows<T>(
  rows: readonly T[],
  columns: readonly DataTableColumn<T>[],
  sorting: readonly DataTableSortState[],
): T[] {
  const copy = [...rows];
  if (sorting.length === 0) return copy;
  const keys: { column: DataTableColumn<T>; desc: boolean }[] = [];
  for (const state of sorting) {
    const column = columns.find((candidate) => candidate.id === state.id);
    if (column === undefined || column.sortable === false) continue;
    keys.push({ column, desc: state.desc });
  }
  if (keys.length === 0) return copy;
  copy.sort((a, b) => {
    for (const key of keys) {
      const aValue = columnSortValue(a, key.column);
      const bValue = columnSortValue(b, key.column);
      const aMissing = isMissingValue(aValue);
      const bMissing = isMissingValue(bValue);
      // Missing values stay last in both directions.
      if (aMissing || bMissing) {
        if (aMissing && bMissing) continue;
        return aMissing ? 1 : -1;
      }
      const compared = compareColumnValues(key.column.kind, aValue, bValue);
      if (compared !== 0) return key.desc ? -compared : compared;
    }
    return 0;
  });
  return copy;
}

/**
 * Group rows by the key extracted from each row. Groups appear in the
 * order their key first appears, unless an explicit order list is given:
 * listed keys come first in list order, unlisted keys follow in
 * first-appearance order, and listed keys with no rows are omitted. The
 * label defaults to the key. When a subtotal is given, each group carries
 * its exact subtotal, formatted. Input rows are not mutated.
 */
export function groupTableRows<T>(
  rows: readonly T[],
  getKey: (row: T) => string,
  getLabel?: (key: string, rows: readonly T[]) => string,
  order?: readonly string[],
  subtotal?: DataTableSubtotal<T>,
): DataTableGroup<T>[] {
  const byKey = new Map<string, T[]>();
  for (const row of rows) {
    const key = getKey(row);
    const bucket = byKey.get(key);
    if (bucket === undefined) byKey.set(key, [row]);
    else bucket.push(row);
  }
  let keys: string[];
  if (order === undefined || order.length === 0) {
    keys = [...byKey.keys()];
  } else {
    const listed = order.filter((key) => byKey.has(key));
    const unlisted = [...byKey.keys()].filter((key) => !listed.includes(key));
    keys = [...listed, ...unlisted];
  }
  return keys.map((key) => {
    const groupRows = byKey.get(key) ?? [];
    const group: DataTableGroup<T> = {
      key,
      label: getLabel !== undefined ? getLabel(key, groupRows) : key,
      rows: groupRows,
    };
    if (subtotal !== undefined) {
      const total = sumDecimalText(groupRows.map((row) => subtotal.value(row)));
      group.subtotalText = subtotal.format(total);
    }
    return group;
  });
}

/**
 * Compute one summary cell per column that declares a summaryValue and
 * whose kind is summable (money or quantity), in column order. The total is
 * the exact sum over the given rows (zero for no rows), formatted with
 * summaryFormat when present, else as its exact decimal text. Other columns
 * produce no cell, even when they declare a summaryValue.
 */
export function computeSummaryCells<T>(
  rows: readonly T[],
  columns: readonly DataTableColumn<T>[],
): DataTableSummaryCell[] {
  const cells: DataTableSummaryCell[] = [];
  for (const column of columns) {
    if (column.summaryValue === undefined || !isSummableColumnKind(column.kind)) continue;
    const total = sumDecimalText(rows.map((row) => column.summaryValue?.(row) ?? '0'));
    cells.push({
      columnId: column.id,
      text: column.summaryFormat !== undefined ? column.summaryFormat(total) : total,
    });
  }
  return cells;
}

const FORMULA_LEADING_CHARS = new Set(['=', '+', '-', '@', '\t', '\r']);

/**
 * Escape one CSV cell per RFC 4180: cells containing a comma, a double
 * quote, CR, or LF are wrapped in double quotes with embedded quotes
 * doubled. String cells whose first character would start a spreadsheet
 * formula (`=`, `+`, `-`, `@`, tab, or CR) are neutralized by prefixing a
 * single quote, applied before quoting. Numeric values are written as
 * plain numbers, never prefixed, because a number cannot start a formula.
 * Null and undefined render as an empty cell.
 */
export function escapeCsvCell(raw: string | number | null | undefined): string {
  if (raw === null || raw === undefined) return '';
  let text = typeof raw === 'string' ? raw : String(raw);
  if (typeof raw === 'string' && text.length > 0 && FORMULA_LEADING_CHARS.has(text.charAt(0))) {
    text = `'${text}`;
  }
  if (
    text.includes(',') ||
    text.includes('"') ||
    text.includes('\r') ||
    text.includes('\n')
  ) {
    return `"${text.replaceAll('"', '""')}"`;
  }
  return text;
}

/**
 * Serialize rows to CSV text: one header line from the column specs, then
 * one line per row, joined by CRLF with no trailing line break. Every
 * header and cell passes through escapeCsvCell. With no columns the
 * result is empty; with no rows the result is the header line alone.
 */
export function serializeCsv<T>(
  rows: readonly T[],
  columns: readonly CsvColumnSpec<T>[],
): string {
  if (columns.length === 0) return '';
  const lines: string[] = [columns.map((column) => escapeCsvCell(column.header)).join(',')];
  for (const row of rows) {
    lines.push(columns.map((column) => escapeCsvCell(column.value(row))).join(','));
  }
  return lines.join('\r\n');
}

/**
 * Download CSV text in the browser: the content gains a UTF-8 byte order
 * mark (unless it already starts with one) so spreadsheet tools detect
 * the encoding, then it is saved through a Blob object URL and a
 * temporary download link, which is removed and its object URL revoked
 * after the click. Outside a browser document this is a no-op. Returns
 * true when the download ran and false when it did not.
 */
export function downloadCsv(filename: string, csvContent: string): boolean {
  if (typeof document === 'undefined' || document.body === null) return false;
  if (typeof URL === 'undefined' || typeof Blob === 'undefined') return false;
  const content = csvContent.charCodeAt(0) === 0xfeff ? csvContent : `\uFEFF${csvContent}`;
  const blob = new Blob([content], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
  return true;
}

/** Whether a table shows its row actions as one inline button or as a menu in every row. */
export type DataTableRowActionMode = 'inline' | 'menu';

/**
 * The row action control of a whole table, decided from the union of the
 * distinct action labels of all rows. Up to two distinct actions show inline
 * in each row; three or more show as a menu in each row. A table never mixes
 * the two, so the actions column keeps one shape. A table with no actions at
 * all is inline.
 */
export function rowActionMode(
  actionLists: readonly (readonly DataTableRowAction[])[],
): DataTableRowActionMode {
  const labels = new Set<string>();
  for (const actions of actionLists) {
    for (const action of actions) labels.add(action.label);
  }
  return labels.size > 2 ? 'menu' : 'inline';
}

/**
 * The accessible name of a row's select checkbox. It names the row by its
 * first visible text, and by its id only when the row has no text.
 */
export function rowSelectLabel(selectRowLabel: string, rowText: string, rowId: string): string {
  return `${selectRowLabel}: ${rowText !== '' ? rowText : rowId}`;
}

/**
 * The visibility tier of a column. A status column always shows, at every
 * container size, so a row's state stays visible on a phone; other columns
 * keep their declared priority.
 */
export function columnVisibilityPriority<T>(
  column: DataTableColumn<T>,
): DataTableColumnPriority | undefined {
  return column.kind === 'status' ? 'primary' : column.priority;
}

/** The inputs of one uniform table item count label. */
export interface TableCountOptions {
  /** How many rows are shown. */
  shown: number;
  /** How many rows exist in total. When given, the label reads as a range. */
  total?: number | null | undefined;
  /** Whether more rows can load. Reads as a loaded count when no total is given. */
  hasMore?: boolean | undefined;
  /** Locale for number formatting. Defaults to the runtime locale. */
  locale?: string | undefined;
  /** Template used when a total is given. Defaults to 'Showing {shown} of {total}'. */
  showingOfLabel?: string | undefined;
  /** Template used while more rows can load. Defaults to '{shown} loaded'. */
  loadedLabel?: string | undefined;
  /** Template used with neither a total nor more rows. Defaults to '{shown} shown'. */
  countLabel?: string | undefined;
}

/**
 * Formats one uniform table item count label: 'Showing {shown} of {total}'
 * when a total is given, '{shown} loaded' while more rows can load, and
 * '{shown} shown' otherwise. Numbers use the given locale.
 */
export function formatTableCount(options: TableCountOptions): string {
  const formatter = new Intl.NumberFormat(options.locale);
  const safeShown =
    Number.isFinite(options.shown) && options.shown > 0 ? Math.floor(options.shown) : 0;
  const shownText = formatter.format(safeShown);
  if (options.total !== undefined && options.total !== null && Number.isFinite(options.total)) {
    const safeTotal = Math.max(safeShown, Math.floor(options.total));
    const template = options.showingOfLabel ?? 'Showing {shown} of {total}';
    return template
      .replaceAll('{shown}', shownText)
      .replaceAll('{total}', formatter.format(safeTotal));
  }
  if (options.hasMore === true) {
    const template = options.loadedLabel ?? '{shown} loaded';
    return template.replaceAll('{shown}', shownText);
  }
  const template = options.countLabel ?? '{shown} shown';
  return template.replaceAll('{shown}', shownText);
}
