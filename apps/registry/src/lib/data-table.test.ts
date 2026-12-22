import { describe, expect, it } from 'vitest';
import {
  columnVisibilityPriority,
  rowActionMode,
  rowSelectLabel,
  type DataTableColumn,
  type DataTableRowAction,
} from '#blocks/table-helpers.js';

interface Row {
  id: string;
  name: string;
}

const open: DataTableRowAction = { label: 'Open' };
const archive: DataTableRowAction = { label: 'Archive', destructive: true };
const rename: DataTableRowAction = { label: 'Rename' };

function column(overrides: Partial<DataTableColumn<Row>>): DataTableColumn<Row> {
  return { id: 'col', header: 'Column', kind: 'text', ...overrides };
}

describe('rowActionMode', () => {
  it('shows inline when the table has no rows', () => {
    expect(rowActionMode([])).toBe('inline');
  });

  it('shows one distinct label inline', () => {
    expect(rowActionMode([[open], [open], [open]])).toBe('inline');
  });

  it('shows two distinct labels inline, even when they come from different rows', () => {
    expect(rowActionMode([[open], [archive]])).toBe('inline');
  });

  it('shows three distinct labels as a menu', () => {
    expect(rowActionMode([[open], [archive], [rename]])).toBe('menu');
  });

  it('shows a menu when one row offers three actions', () => {
    expect(rowActionMode([[open, archive, rename]])).toBe('menu');
  });

  it('counts a label repeated across rows once', () => {
    expect(rowActionMode([[open], [open], [open], [archive], [archive]])).toBe('inline');
  });
});

describe('rowSelectLabel', () => {
  it('names the row by its visible text', () => {
    const label = rowSelectLabel('Select row', 'Quarterly report', 'row-1');
    expect(label).toContain('Quarterly report');
    expect(label).not.toContain('row-1');
  });

  it('falls back to the row id when the row has no text', () => {
    expect(rowSelectLabel('Select row', '', 'row-1')).toContain('row-1');
  });
});

describe('columnVisibilityPriority', () => {
  it('keeps a status column visible at every container size', () => {
    expect(columnVisibilityPriority(column({ kind: 'status', priority: 'optional' }))).toBe('primary');
  });

  it('keeps the declared priority of a money column', () => {
    expect(columnVisibilityPriority(column({ kind: 'money', priority: 'optional' }))).toBe('optional');
  });

  it('reports no priority for a text column that declares none', () => {
    expect(columnVisibilityPriority(column({ kind: 'text' }))).toBeUndefined();
  });
});
