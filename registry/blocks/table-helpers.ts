import type { Snippet } from 'svelte';

/** One data column of a block data table. */
export interface DataTableColumn<T> {
  id: string;
  header: string;
  accessor?: (row: T) => string | number | null | undefined;
  align?: 'left' | 'right';
  numeric?: boolean;
  sortable?: boolean;
  sortValue?: (row: T) => string | number;
  cell?: Snippet<[T]>;
  headerClass?: string;
  cellClass?: string;
}

/** One action offered for a table row. */
export interface DataTableRowAction {
  label: string;
  href?: string;
  onSelect?: () => void;
  destructive?: boolean;
  disabled?: boolean;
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
}

/**
 * Render a cell value as text. Missing values render as an empty string,
 * never as 'undefined' or 'null'.
 */
export function formatCellText(value: string | number | null | undefined): string {
  if (value === null || value === undefined) return '';
  return String(value);
}

/** Right alignment with tabular numerals for numeric columns. */
export function numericCellClass(numeric?: boolean, align?: 'left' | 'right'): string {
  return numeric === true || align === 'right' ? 'text-right tabular-nums' : '';
}
