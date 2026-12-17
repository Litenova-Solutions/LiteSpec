import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  columnKindCellClass,
  columnPriorityClass,
  columnTruncates,
  compareDecimalText,
  compareTableValues,
  computeSummaryCells,
  dataTableColumnKinds,
  defaultHiddenColumnIds,
  downloadCsv,
  escapeCsvCell,
  formatCellText,
  formatTableCount,
  groupTableRows,
  isSummableColumnKind,
  serializeCsv,
  sortTableRows,
  sumDecimalText,
  toggleHiddenColumn,
  type CsvColumnSpec,
  type DataTableColumn,
} from '#blocks/table-helpers.js';
import { createClientTableQuery } from '#blocks/client-table-query.svelte.js';

interface Row {
  id: string;
  name: string;
  category: string;
  status: string;
  amount: string | null;
}

const rows: Row[] = [
  { id: 'r1', name: 'Alpha apples', category: 'food', status: 'paid', amount: '30' },
  { id: 'r2', name: 'Beta books', category: 'goods', status: 'open', amount: '10' },
  { id: 'r3', name: 'Gamma grains', category: 'food', status: 'open', amount: '20' },
  { id: 'r4', name: 'Delta desks', category: 'goods', status: 'paid', amount: null },
  { id: 'r5', name: 'alpha pens', category: 'goods', status: 'paid', amount: '20' },
];

const columns: DataTableColumn<Row>[] = [
  { id: 'name', header: 'Name', kind: 'text', accessor: (row) => row.name, sortable: true },
  { id: 'category', header: 'Category', kind: 'text', accessor: (row) => row.category, sortable: true },
  {
    id: 'status',
    header: 'Status',
    kind: 'status',
    accessor: (row) => row.status,
    sortable: true,
    priority: 'secondary',
    hideable: true,
  },
  {
    id: 'amount',
    header: 'Amount',
    kind: 'money',
    accessor: (row) => row.amount,
    sortable: true,
    summaryValue: (row) => row.amount ?? '0',
    summaryFormat: (total) => `total:${total}`,
  },
  {
    id: 'note',
    header: 'Note',
    kind: 'quantity',
    accessor: () => null,
    defaultHidden: true,
    summaryValue: () => '1',
  },
];

function ids(list: readonly Row[]): string[] {
  return list.map((row) => row.id);
}

describe('dataTableColumnKinds', () => {
  it('lists the seven column kinds of the specification', () => {
    expect([...dataTableColumnKinds]).toEqual([
      'money',
      'quantity',
      'date',
      'date-time',
      'status',
      'id',
      'text',
    ]);
  });
});

describe('formatCellText', () => {
  it('renders missing values as an empty string', () => {
    expect(formatCellText(null)).toBe('');
    expect(formatCellText(undefined)).toBe('');
  });

  it('renders zero and text as-is', () => {
    expect(formatCellText(0)).toBe('0');
    expect(formatCellText(42)).toBe('42');
    expect(formatCellText('')).toBe('');
    expect(formatCellText('Alpha')).toBe('Alpha');
  });
});

describe('isSummableColumnKind', () => {
  it('sums money and quantity columns only', () => {
    expect(isSummableColumnKind('money')).toBe(true);
    expect(isSummableColumnKind('quantity')).toBe(true);
    for (const kind of ['date', 'date-time', 'status', 'id', 'text'] as const) {
      expect(isSummableColumnKind(kind)).toBe(false);
    }
  });
});

describe('columnKindCellClass', () => {
  it('right-aligns money and quantity with tabular numerals and no wrapping', () => {
    for (const kind of ['money', 'quantity'] as const) {
      const className = columnKindCellClass(kind);
      expect(className).toContain('text-end');
      expect(className).toContain('tabular-nums');
      expect(className).toContain('whitespace-nowrap');
      expect(className).not.toContain('text-right');
    }
  });

  it('never wraps date, date-time, id and status cells', () => {
    for (const kind of ['date', 'date-time', 'id', 'status'] as const) {
      expect(columnKindCellClass(kind)).toContain('whitespace-nowrap');
      expect(columnKindCellClass(kind)).not.toContain('text-end');
    }
  });

  it('leaves text cells at the default alignment', () => {
    expect(columnKindCellClass('text')).not.toContain('text-end');
    expect(columnKindCellClass('text')).not.toContain('tabular-nums');
  });
});

describe('columnTruncates', () => {
  it('truncates text columns by default', () => {
    expect(columnTruncates({ kind: 'text' })).toBe(true);
  });

  it('does not truncate when wrap is true or truncate is false', () => {
    expect(columnTruncates({ kind: 'text', wrap: true })).toBe(false);
    expect(columnTruncates({ kind: 'text', truncate: false })).toBe(false);
    // Wrap wins over truncate.
    expect(columnTruncates({ kind: 'text', truncate: true, wrap: true })).toBe(false);
  });

  it('never truncates non-text kinds, even when truncate is set', () => {
    for (const kind of ['money', 'quantity', 'date', 'date-time', 'status', 'id'] as const) {
      expect(columnTruncates({ kind, truncate: true })).toBe(false);
    }
  });
});

describe('columnPriorityClass', () => {
  it('maps each priority to its container visibility class', () => {
    expect(columnPriorityClass()).toBe('');
    expect(columnPriorityClass('primary')).toBe('');
    expect(columnPriorityClass('secondary')).toBe('hidden @md:table-cell');
    expect(columnPriorityClass('optional')).toBe('hidden @3xl:table-cell');
  });
});

describe('sumDecimalText', () => {
  it('adds integer texts exactly', () => {
    expect(sumDecimalText(['30', '10', '20'])).toBe('60');
  });

  it('keeps the largest fraction length of the inputs', () => {
    expect(sumDecimalText(['30', '10.5'])).toBe('40.5');
    expect(sumDecimalText(['0.10', '0.20'])).toBe('0.30');
  });

  it('avoids floating point error where a float sum would drift', () => {
    // 0.1 + 0.2 is 0.30000000000000004 as floats.
    expect(sumDecimalText(['0.1', '0.2'])).toBe('0.3');
  });

  it('keeps digits beyond the safe integer range exact', () => {
    // As floats 9007199254740993 rounds to 9007199254740992.
    expect(sumDecimalText(['9007199254740993', '1'])).toBe('9007199254740994');
  });

  it('handles negative values, including a total that crosses zero', () => {
    expect(sumDecimalText(['-0.10', '0.05'])).toBe('-0.05');
    expect(sumDecimalText(['-5', '5'])).toBe('0');
  });

  it('sums no values to zero', () => {
    expect(sumDecimalText([])).toBe('0');
  });

  it('throws on text that is not an exact decimal', () => {
    expect(() => sumDecimalText(['1e3'])).toThrow(RangeError);
    expect(() => sumDecimalText(['12,50'])).toThrow(RangeError);
    expect(() => sumDecimalText(['+5'])).toThrow(RangeError);
  });
});

describe('compareDecimalText', () => {
  it('orders by value, not by text', () => {
    expect(compareDecimalText('9.50', '10.00')).toBeLessThan(0);
    expect(compareDecimalText('10.00', '9.50')).toBeGreaterThan(0);
    expect(compareDecimalText('-1', '0')).toBeLessThan(0);
  });

  it('treats equal values as equal even when written differently', () => {
    expect(compareDecimalText('2', '2.0')).toBe(0);
    expect(compareDecimalText('-0', '0')).toBe(0);
  });

  it('throws on text that is not an exact decimal', () => {
    expect(() => compareDecimalText('1e3', '5')).toThrow(RangeError);
  });
});

describe('compareTableValues', () => {
  it('compares numbers numerically', () => {
    expect(compareTableValues(2, 10)).toBeLessThan(0);
    expect(compareTableValues(10, 2)).toBeGreaterThan(0);
    expect(compareTableValues(7, 7)).toBe(0);
    expect(compareTableValues(-1, 0)).toBeLessThan(0);
  });

  it('compares text with locale collation and natural numeric order', () => {
    expect(compareTableValues('apple', 'banana')).toBeLessThan(0);
    expect(compareTableValues('banana', 'apple')).toBeGreaterThan(0);
    expect(compareTableValues('same', 'same')).toBe(0);
    // Numeric collation orders embedded numbers by value, not by code point.
    expect(compareTableValues('10', '2')).toBeGreaterThan(0);
    expect(compareTableValues('item2', 'item10')).toBeLessThan(0);
    expect(compareTableValues('item10', 'item2')).toBeGreaterThan(0);
    // Base sensitivity ignores case differences.
    expect(compareTableValues('alpha', 'Alpha')).toBe(0);
    expect(compareTableValues('Alpha', 'alpha')).toBe(0);
  });

  it('sorts missing values after present values and compares them equal', () => {
    expect(compareTableValues(null, 'a')).toBe(1);
    expect(compareTableValues('a', undefined)).toBe(-1);
    expect(compareTableValues(null, undefined)).toBe(0);
    expect(compareTableValues(Number.NaN, 1)).toBe(1);
    expect(compareTableValues(1, Number.NaN)).toBe(-1);
    expect(compareTableValues(Number.NaN, null)).toBe(0);
  });
});

describe('sortTableRows', () => {
  it('sorts ascending and descending by a column accessor', () => {
    expect(ids(sortTableRows(rows, columns, [{ id: 'amount', desc: false }]))).toEqual([
      'r2',
      'r3',
      'r5',
      'r1',
      'r4',
    ]);
    expect(ids(sortTableRows(rows, columns, [{ id: 'amount', desc: true }]))).toEqual([
      'r1',
      'r3',
      'r5',
      'r2',
      'r4',
    ]);
  });

  it('keeps missing values last in both directions', () => {
    const asc = sortTableRows(rows, columns, [{ id: 'amount', desc: false }]);
    const desc = sortTableRows(rows, columns, [{ id: 'amount', desc: true }]);
    expect(asc[asc.length - 1]?.id).toBe('r4');
    expect(desc[desc.length - 1]?.id).toBe('r4');
  });

  it('sorts money text by exact value, not as text', () => {
    // As text "9.50" would sort after "10.00"; by value it comes first.
    const priced: Row[] = [
      { id: 'a', name: 'A', category: 'x', status: 'paid', amount: '10.00' },
      { id: 'b', name: 'B', category: 'x', status: 'paid', amount: '9.50' },
      { id: 'c', name: 'C', category: 'x', status: 'paid', amount: '-0.25' },
    ];
    expect(ids(sortTableRows(priced, columns, [{ id: 'amount', desc: false }]))).toEqual([
      'c',
      'b',
      'a',
    ]);
  });

  it('applies later keys only within equal earlier keys and stays stable', () => {
    const sorted = sortTableRows(rows, columns, [
      { id: 'category', desc: false },
      { id: 'amount', desc: true },
    ]);
    expect(ids(sorted)).toEqual(['r1', 'r3', 'r5', 'r2', 'r4']);
    const categoryOnly = sortTableRows(rows, columns, [{ id: 'category', desc: false }]);
    expect(ids(categoryOnly)).toEqual(['r1', 'r3', 'r2', 'r4', 'r5']);
  });

  it('prefers sortValue over accessor and falls back to the row field', () => {
    const byLength: DataTableColumn<Row>[] = [
      {
        id: 'name',
        header: 'Name',
        kind: 'text',
        accessor: (row) => row.name,
        sortValue: (row) => row.name.length,
        sortable: true,
      },
    ];
    // Name lengths: r2 and r5 are 10, r4 is 11, r1 and r3 are 12.
    expect(ids(sortTableRows(rows, byLength, [{ id: 'name', desc: false }]))).toEqual([
      'r2',
      'r5',
      'r4',
      'r1',
      'r3',
    ]);
    const byField: DataTableColumn<Row>[] = [{ id: 'status', header: 'Status', kind: 'status' }];
    expect(ids(sortTableRows(rows, byField, [{ id: 'status', desc: false }]))).toEqual([
      'r2',
      'r3',
      'r1',
      'r4',
      'r5',
    ]);
  });

  it('ignores unknown and non-sortable keys and copies when sorting is empty', () => {
    expect(ids(sortTableRows(rows, columns, [{ id: 'nope', desc: false }]))).toEqual(ids(rows));
    const locked: DataTableColumn<Row>[] = [
      { id: 'name', header: 'Name', kind: 'text', accessor: (row) => row.name, sortable: false },
    ];
    expect(ids(sortTableRows(rows, locked, [{ id: 'name', desc: false }]))).toEqual(ids(rows));
    const unsorted = sortTableRows(rows, columns, []);
    expect(ids(unsorted)).toEqual(ids(rows));
    expect(unsorted).not.toBe(rows);
  });

  it('never mutates the input rows', () => {
    const input = [...rows];
    sortTableRows(input, columns, [{ id: 'amount', desc: false }]);
    expect(ids(input)).toEqual(['r1', 'r2', 'r3', 'r4', 'r5']);
  });
});

describe('groupTableRows', () => {
  it('groups in first-appearance order with the key as the default label', () => {
    const groups = groupTableRows(rows, (row) => row.category);
    expect(groups.map((group) => group.key)).toEqual(['food', 'goods']);
    expect(groups.map((group) => group.label)).toEqual(['food', 'goods']);
    expect(groups.map((group) => ids(group.rows))).toEqual([
      ['r1', 'r3'],
      ['r2', 'r4', 'r5'],
    ]);
    expect(groups[0]?.subtotalText).toBeUndefined();
  });

  it('applies an explicit order, appends unlisted keys, and omits empty listed keys', () => {
    const groups = groupTableRows(rows, (row) => row.category, undefined, [
      'goods',
      'missing',
      'food',
    ]);
    expect(groups.map((group) => group.key)).toEqual(['goods', 'food']);
    const partial = groupTableRows(rows, (row) => row.category, undefined, ['goods']);
    expect(partial.map((group) => group.key)).toEqual(['goods', 'food']);
  });

  it('derives labels from the key and its rows', () => {
    const groups = groupTableRows(rows, (row) => row.category, (key, groupRows) =>
      `${key} (${groupRows.length})`,
    );
    expect(groups.map((group) => group.label)).toEqual(['food (2)', 'goods (3)']);
  });

  it('computes an exact formatted subtotal per group and handles no rows', () => {
    const groups = groupTableRows(rows, (row) => row.category, undefined, undefined, {
      value: (row) => row.amount ?? '0',
      format: (total) => `sub:${total}`,
    });
    expect(groups.map((group) => group.subtotalText)).toEqual(['sub:50', 'sub:30']);
    expect(groupTableRows([], (row: Row) => row.category)).toEqual([]);
  });
});

describe('computeSummaryCells', () => {
  it('sums each summable column and formats with summaryFormat when present', () => {
    expect(computeSummaryCells(rows, columns)).toEqual([
      { columnId: 'amount', text: 'total:80' },
      { columnId: 'note', text: '5' },
    ]);
  });

  it('keeps the exact decimal text of a default total', () => {
    const priced: DataTableColumn<Row>[] = [
      {
        id: 'amount',
        header: 'Amount',
        kind: 'money',
        accessor: (row) => row.amount,
        summaryValue: (row) => row.amount ?? '0',
      },
    ];
    const cents: Row[] = [
      { id: 'a', name: 'A', category: 'x', status: 'paid', amount: '0.10' },
      { id: 'b', name: 'B', category: 'x', status: 'paid', amount: '0.20' },
    ];
    expect(computeSummaryCells(cents, priced)).toEqual([{ columnId: 'amount', text: '0.30' }]);
  });

  it('totals zero for no rows and emits no cells without summary columns', () => {
    expect(computeSummaryCells([], columns)).toEqual([
      { columnId: 'amount', text: 'total:0' },
      { columnId: 'note', text: '0' },
    ]);
    const plain: DataTableColumn<Row>[] = [
      { id: 'name', header: 'Name', kind: 'text', accessor: (row) => row.name },
    ];
    expect(computeSummaryCells(rows, plain)).toEqual([]);
  });

  it('produces no total for a non-summable kind that declares a summaryValue', () => {
    const dated: DataTableColumn<Row>[] = [
      {
        id: 'status',
        header: 'Status',
        kind: 'status',
        accessor: (row) => row.status,
        summaryValue: () => '1',
      },
    ];
    expect(computeSummaryCells(rows, dated)).toEqual([]);
  });

  it('throws rather than total a summary value that is not an exact decimal', () => {
    const broken: DataTableColumn<Row>[] = [
      {
        id: 'amount',
        header: 'Amount',
        kind: 'money',
        accessor: (row) => row.amount,
        summaryValue: () => '1e3',
      },
    ];
    expect(() => computeSummaryCells(rows, broken)).toThrow(RangeError);
  });
});

describe('escapeCsvCell', () => {
  it('leaves plain text and numbers untouched', () => {
    expect(escapeCsvCell('plain')).toBe('plain');
    expect(escapeCsvCell(' leading space')).toBe(' leading space');
    expect(escapeCsvCell(42)).toBe('42');
    expect(escapeCsvCell(-5)).toBe('-5');
    expect(escapeCsvCell(0)).toBe('0');
    expect(escapeCsvCell(null)).toBe('');
    expect(escapeCsvCell(undefined)).toBe('');
  });

  it('quotes cells with commas, quotes, or line breaks per RFC 4180', () => {
    expect(escapeCsvCell('a,b')).toBe('"a,b"');
    expect(escapeCsvCell('say "hi"')).toBe('"say ""hi"""');
    expect(escapeCsvCell('line1\nline2')).toBe('"line1\nline2"');
    expect(escapeCsvCell('a\rb')).toBe('"a\rb"');
    expect(escapeCsvCell('trailing,')).toBe('"trailing,"');
  });

  it('neutralizes spreadsheet formula prefixes in string cells', () => {
    expect(escapeCsvCell('=SUM(A1:A2)')).toBe("'=SUM(A1:A2)");
    expect(escapeCsvCell('+cmd')).toBe("'+cmd");
    expect(escapeCsvCell('-cmd')).toBe("'-cmd");
    expect(escapeCsvCell('@cmd')).toBe("'@cmd");
    expect(escapeCsvCell('\tcmd')).toBe("'\tcmd");
    expect(escapeCsvCell('\rcmd')).toBe('"\'\rcmd"');
  });

  it('neutralizes before quoting when a formula cell also needs quotes', () => {
    expect(escapeCsvCell('=a,b')).toBe('"\'=a,b"');
  });
});

describe('serializeCsv', () => {
  const csvColumns: CsvColumnSpec<Row>[] = [
    { header: 'Name', value: (row) => row.name },
    { header: 'Amount, net', value: (row) => row.amount },
    { header: 'Status', value: (row) => row.status },
  ];

  it('joins header and rows with CRLF and no trailing line break', () => {
    expect(serializeCsv(rows.slice(0, 2), csvColumns)).toBe(
      'Name,"Amount, net",Status\r\nAlpha apples,30,paid\r\nBeta books,10,open',
    );
  });

  it('escapes headers and formula-like cells and renders null as empty', () => {
    const tricky: Row[] = [
      { id: 'x', name: '=SUM(A1)', category: 'food', status: 'open', amount: null },
    ];
    expect(serializeCsv(tricky, csvColumns)).toBe(
      'Name,"Amount, net",Status\r\n\'=SUM(A1),,open',
    );
  });

  it('returns only the header for no rows and empty text for no columns', () => {
    expect(serializeCsv([], csvColumns)).toBe('Name,"Amount, net",Status');
    expect(serializeCsv(rows, [])).toBe('');
  });
});

describe('downloadCsv', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('is a no-op without a document and reports false', () => {
    expect(() => downloadCsv('rows.csv', 'a,b')).not.toThrow();
    expect(downloadCsv('rows.csv', 'a,b')).toBe(false);
  });

  it('saves BOM-prefixed CSV through a Blob URL and revokes it', async () => {
    let capturedBlob: Blob | undefined;
    const click = vi.fn();
    const remove = vi.fn();
    const appendChild = vi.fn();
    const anchor = {
      href: '',
      download: '',
      click,
      remove,
    };
    const createObjectURL = vi.fn((blob: Blob) => {
      capturedBlob = blob;
      return 'blob:csv-test';
    });
    const revokeObjectURL = vi.fn();
    vi.stubGlobal('document', {
      body: { appendChild },
      createElement: vi.fn(() => anchor),
    });
    vi.stubGlobal('URL', { createObjectURL, revokeObjectURL });

    expect(downloadCsv('rows.csv', 'a,b\r\n1,2')).toBe(true);

    expect(createObjectURL).toHaveBeenCalledTimes(1);
    expect(capturedBlob?.type).toBe('text/csv;charset=utf-8;');
    const bytes = new Uint8Array((await capturedBlob?.arrayBuffer()) ?? new ArrayBuffer(0));
    expect([...bytes]).toEqual([
      0xef, 0xbb, 0xbf, 0x61, 0x2c, 0x62, 0x0d, 0x0a, 0x31, 0x2c, 0x32,
    ]);
    expect(anchor.href).toBe('blob:csv-test');
    expect(anchor.download).toBe('rows.csv');
    expect(appendChild).toHaveBeenCalledWith(anchor);
    expect(click).toHaveBeenCalledTimes(1);
    expect(remove).toHaveBeenCalledTimes(1);
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:csv-test');
  });

  it('does not double the byte order mark', async () => {
    let capturedBlob: Blob | undefined;
    const anchor = { href: '', download: '', click: vi.fn(), remove: vi.fn() };
    vi.stubGlobal('document', {
      body: { appendChild: vi.fn() },
      createElement: vi.fn(() => anchor),
    });
    vi.stubGlobal('URL', {
      createObjectURL: vi.fn((blob: Blob) => {
        capturedBlob = blob;
        return 'blob:csv-test';
      }),
      revokeObjectURL: vi.fn(),
    });

    expect(downloadCsv('rows.csv', '﻿a,b')).toBe(true);

    const bytes = new Uint8Array((await capturedBlob?.arrayBuffer()) ?? new ArrayBuffer(0));
    expect([...bytes]).toEqual([0xef, 0xbb, 0xbf, 0x61, 0x2c, 0x62]);
  });
});

describe('defaultHiddenColumnIds', () => {
  it('returns columns marked defaultHidden in declaration order', () => {
    expect(defaultHiddenColumnIds(columns)).toEqual(['note']);
    expect(
      defaultHiddenColumnIds<Row>([
        { id: 'a', header: 'A', kind: 'text', defaultHidden: true },
        { id: 'b', header: 'B', kind: 'text' },
        { id: 'c', header: 'C', kind: 'text', defaultHidden: true, hideable: true },
      ]),
    ).toEqual(['a', 'c']);
  });

  it('returns no ids for no columns and for columns not marked hidden', () => {
    expect(defaultHiddenColumnIds<Row>([])).toEqual([]);
    expect(
      defaultHiddenColumnIds<Row>([
        { id: 'a', header: 'A', kind: 'text' },
        { id: 'b', header: 'B', kind: 'text', defaultHidden: false },
        { id: 'c', header: 'C', kind: 'text', defaultHidden: undefined },
      ]),
    ).toEqual([]);
  });

  it('excludes non-hideable columns even when marked defaultHidden', () => {
    expect(
      defaultHiddenColumnIds<Row>([
        { id: 'locked', header: 'Locked', kind: 'text', defaultHidden: true, hideable: false },
        { id: 'open', header: 'Open', kind: 'text', defaultHidden: true },
        { id: 'plain', header: 'Plain', kind: 'text', defaultHidden: true, hideable: undefined },
      ]),
    ).toEqual(['open', 'plain']);
  });

  it('lists a duplicated column id once', () => {
    expect(
      defaultHiddenColumnIds<Row>([
        { id: 'note', header: 'Note', kind: 'text', defaultHidden: true },
        { id: 'note', header: 'Note again', kind: 'text', defaultHidden: true },
      ]),
    ).toEqual(['note']);
  });
});

describe('toggleHiddenColumn', () => {
  it('hides a visible column and shows a hidden column again', () => {
    expect(toggleHiddenColumn([], 'status', columns)).toEqual(['status']);
    expect(toggleHiddenColumn(['status'], 'status', columns)).toEqual([]);
    expect(toggleHiddenColumn(['note'], 'status', columns)).toEqual(['note', 'status']);
    expect(toggleHiddenColumn(['note', 'status'], 'note', columns)).toEqual(['status']);
  });

  it('refuses to hide a non-hideable column', () => {
    const locked: DataTableColumn<Row>[] = [
      { id: 'name', header: 'Name', kind: 'text', hideable: false },
      { id: 'amount', header: 'Amount', kind: 'money' },
    ];
    expect(toggleHiddenColumn([], 'name', locked)).toEqual([]);
    expect(toggleHiddenColumn([], 'amount', locked)).toEqual(['amount']);
  });

  it('shows a non-hideable column named by a stale hidden list', () => {
    const locked: DataTableColumn<Row>[] = [
      { id: 'name', header: 'Name', kind: 'text', hideable: false },
      { id: 'amount', header: 'Amount', kind: 'money' },
    ];
    expect(toggleHiddenColumn(['name'], 'name', locked)).toEqual([]);
  });

  it('refuses to hide the last visible column', () => {
    const single: DataTableColumn<Row>[] = [{ id: 'only', header: 'Only', kind: 'text' }];
    expect(toggleHiddenColumn([], 'only', single)).toEqual([]);
    const pair: DataTableColumn<Row>[] = [
      { id: 'a', header: 'A', kind: 'text' },
      { id: 'b', header: 'B', kind: 'text' },
    ];
    expect(toggleHiddenColumn(['a'], 'b', pair)).toEqual(['a']);
    expect(toggleHiddenColumn(['a'], 'a', pair)).toEqual([]);
  });

  it('counts a non-hideable column as visible for the last-visible guard', () => {
    const cols: DataTableColumn<Row>[] = [
      { id: 'locked', header: 'Locked', kind: 'text', hideable: false },
      { id: 'a', header: 'A', kind: 'text' },
      { id: 'b', header: 'B', kind: 'text' },
    ];
    // Locked stays visible, so hiding b after a is allowed.
    expect(toggleHiddenColumn(['a'], 'b', cols)).toEqual(['a', 'b']);
    // A stale entry for locked does not hide it, so locked still counts as
    // visible and hiding b is allowed, leaving locked on screen.
    expect(toggleHiddenColumn(['a', 'locked'], 'b', cols)).toEqual(['a', 'locked', 'b']);
  });

  it('leaves the cleaned list unchanged for an unknown column id', () => {
    expect(toggleHiddenColumn(['status'], 'nope', columns)).toEqual(['status']);
    expect(toggleHiddenColumn([], 'nope', columns)).toEqual([]);
    expect(toggleHiddenColumn(['x'], 'x', [])).toEqual(['x']);
    expect(toggleHiddenColumn([], 'x', [])).toEqual([]);
  });

  it('cleans duplicate ids in the current list without mutating it', () => {
    const current = ['status', 'status', 'note', 'status'];
    expect(toggleHiddenColumn(current, 'amount', columns)).toEqual(['status', 'note', 'amount']);
    expect(toggleHiddenColumn(current, 'note', columns)).toEqual(['status']);
    expect(toggleHiddenColumn(current, 'nope', columns)).toEqual(['status', 'note']);
    expect(current).toEqual(['status', 'status', 'note', 'status']);
  });

  it('counts duplicated column declarations once for the last-visible guard', () => {
    const duplicated: DataTableColumn<Row>[] = [
      { id: 'a', header: 'A', kind: 'text' },
      { id: 'a', header: 'A again', kind: 'text' },
      { id: 'b', header: 'B', kind: 'text' },
    ];
    expect(toggleHiddenColumn([], 'a', duplicated)).toEqual(['a']);
    expect(toggleHiddenColumn(['b'], 'a', duplicated)).toEqual(['b']);
  });

  it('returns a new list and never mutates the input list', () => {
    const current = ['status'];
    const shown = toggleHiddenColumn(current, 'status', columns);
    const refused = toggleHiddenColumn(current, 'nope', columns);
    expect(shown).toEqual([]);
    expect(refused).toEqual(['status']);
    expect(refused).not.toBe(current);
    expect(current).toEqual(['status']);
  });
});

describe('createClientTableQuery', () => {
  function makeQuery() {
    return createClientTableQuery<Row>({
      rows,
      columns,
      facets: [{ id: 'status', values: (row) => row.status }],
      rangeValue: (row) => (row.amount === null ? null : Number(row.amount)),
      groupSubtotal: {
        value: (row) => row.amount ?? '0',
        format: (total) => `sub:${total}`,
      },
    });
  }

  it('starts from the documented defaults', () => {
    const query = makeQuery();
    expect(query.search).toBe('');
    expect(query.facets).toEqual({});
    expect(query.rangeMin).toBeNull();
    expect(query.rangeMax).toBeNull();
    expect(query.sorting).toEqual([]);
    expect(query.groupBy).toBeNull();
    expect(query.pageIndex).toBe(0);
    expect(query.pageSize).toBe(25);
    expect(query.hiddenColumnIds).toEqual(['note']);
    expect(query.density).toBe('default');
    expect(ids(query.filteredRows)).toEqual(['r1', 'r2', 'r3', 'r4', 'r5']);
    expect(query.totalCount).toBe(5);
    expect(query.pageCount).toBe(1);
    expect(query.groups).toBeUndefined();
    expect(query.activeFilters).toEqual([]);
  });

  it('honors initial state options', () => {
    const query = createClientTableQuery<Row>({
      rows,
      columns,
      pageSize: 2,
      pageIndex: 1,
      density: 'compact',
      hiddenColumnIds: ['status'],
      sorting: [{ id: 'amount', desc: false }],
      initialFacets: { status: ['paid'] },
      rangeMin: 15,
    });
    expect(query.pageSize).toBe(2);
    expect(query.pageIndex).toBe(1);
    expect(query.density).toBe('compact');
    expect(query.hiddenColumnIds).toEqual(['status']);
    expect(query.sorting).toEqual([{ id: 'amount', desc: false }]);
    expect(query.facets).toEqual({ status: ['paid'] });
    expect(query.rangeMin).toBe(15);
  });

  it('filters by case-insensitive search over column values', () => {
    const query = makeQuery();
    query.search = 'ALPHA';
    expect(ids(query.filteredRows)).toEqual(['r1', 'r5']);
    query.search = '  ';
    expect(query.totalCount).toBe(5);
    query.search = 'gra';
    expect(ids(query.filteredRows)).toEqual(['r3']);
  });

  it('filters by a custom searchText extractor', () => {
    const query = createClientTableQuery<Row>({
      rows,
      columns,
      searchText: (row) => [row.id, row.category],
    });
    query.search = 'goods';
    expect(ids(query.filteredRows)).toEqual(['r2', 'r4', 'r5']);
  });

  it('filters by facets with OR within a facet and AND across facets', () => {
    const query = makeQuery();
    query.facets = { status: ['paid', 'open'] };
    expect(query.totalCount).toBe(5);
    query.facets = { status: ['paid'], category: ['food'] };
    expect(ids(query.filteredRows)).toEqual(['r1']);
  });

  it('reads facet values from a matching column without a definition', () => {
    const query = createClientTableQuery<Row>({ rows, columns });
    query.facets = { category: ['goods'] };
    expect(ids(query.filteredRows)).toEqual(['r2', 'r4', 'r5']);
    expect(query.facetCounts('category')).toEqual({ food: 2, goods: 3 });
  });

  it('counts facets excluding the facet itself but respecting other filters', () => {
    const query = makeQuery();
    query.facets = { status: ['paid'] };
    expect(query.facetCounts('status')).toEqual({ paid: 3, open: 2 });
    query.search = 'alpha';
    expect(query.facetCounts('status')).toEqual({ paid: 2 });
    expect(query.facetCounts('unknown-facet')).toEqual({});
  });

  it('applies inclusive range bounds and excludes rows without a value', () => {
    const query = makeQuery();
    query.rangeMin = 20;
    query.rangeMax = 30;
    expect(ids(query.filteredRows)).toEqual(['r1', 'r3', 'r5']);
    query.rangeMin = null;
    expect(ids(query.filteredRows)).toEqual(['r1', 'r2', 'r3', 'r5']);
    query.rangeMax = 10;
    expect(ids(query.filteredRows)).toEqual(['r2']);
  });

  it('ignores range bounds without a rangeValue extractor', () => {
    const query = createClientTableQuery<Row>({ rows, columns });
    query.rangeMin = 100;
    expect(query.totalCount).toBe(5);
    expect(query.activeFilters).toEqual([]);
  });

  it('sorts through the sorting state and recomputes on change', () => {
    const query = makeQuery();
    query.sorting = [{ id: 'amount', desc: true }];
    expect(ids(query.sortedRows)).toEqual(['r1', 'r3', 'r5', 'r2', 'r4']);
    query.sorting = [];
    expect(ids(query.sortedRows)).toEqual(['r1', 'r2', 'r3', 'r4', 'r5']);
  });

  it('pages the sorted rows and clamps the current page', () => {
    const query = makeQuery();
    query.pageSize = 2;
    query.pageIndex = 1;
    expect(query.pageCount).toBe(3);
    expect(query.currentPageIndex).toBe(1);
    expect(ids(query.pagedRows)).toEqual(['r3', 'r4']);
    query.pageIndex = 9;
    expect(query.currentPageIndex).toBe(2);
    expect(ids(query.pagedRows)).toEqual(['r5']);
    query.search = 'alpha';
    expect(query.pageCount).toBe(1);
    expect(query.currentPageIndex).toBe(0);
    expect(ids(query.pagedRows)).toEqual(['r1', 'r5']);
  });

  it('groups the sorted rows when groupBy is set, with option labels and subtotals', () => {
    const query = createClientTableQuery<Row>({
      rows,
      columns,
      groupLabel: (key, groupRows) => `${key}:${groupRows.length}`,
      groupSubtotal: {
        value: (row) => row.amount ?? '0',
        format: (total) => `sub:${total}`,
      },
    });
    expect(query.groups).toBeUndefined();
    query.groupBy = (row) => row.category;
    expect(query.groups?.map((group) => group.key)).toEqual(['food', 'goods']);
    expect(query.groups?.map((group) => group.label)).toEqual(['food:2', 'goods:3']);
    expect(query.groups?.map((group) => group.subtotalText)).toEqual(['sub:50', 'sub:30']);
    query.groupBy = null;
    expect(query.groups).toBeUndefined();
  });

  it('summarizes every filtered row, not only the current page', () => {
    const query = makeQuery();
    query.pageSize = 1;
    expect(query.summaryCells).toEqual([
      { columnId: 'amount', text: 'total:80' },
      { columnId: 'note', text: '5' },
    ]);
    query.facets = { status: ['paid'] };
    expect(query.summaryCells).toEqual([
      { columnId: 'amount', text: 'total:50' },
      { columnId: 'note', text: '3' },
    ]);
  });

  it('lists active filters for search, facets, and range', () => {
    const query = makeQuery();
    query.search = 'alpha';
    query.facets = { status: ['paid'] };
    query.rangeMin = 10;
    expect(query.activeFilters).toEqual([
      { id: 'search', kind: 'search', value: 'alpha' },
      { id: 'facet:status', kind: 'facet', facetId: 'status', values: ['paid'] },
      { id: 'range', kind: 'range', min: 10, max: null },
    ]);
  });

  it('resetAll clears filters and page but keeps view settings', () => {
    const query = makeQuery();
    query.search = 'alpha';
    query.facets = { status: ['paid'] };
    query.rangeMin = 10;
    query.pageIndex = 3;
    query.sorting = [{ id: 'amount', desc: false }];
    query.density = 'compact';
    query.toggleHiddenColumn('status');
    query.resetAll();
    expect(query.search).toBe('');
    expect(query.facets).toEqual({});
    expect(query.rangeMin).toBeNull();
    expect(query.rangeMax).toBeNull();
    expect(query.pageIndex).toBe(0);
    expect(query.totalCount).toBe(5);
    expect(query.sorting).toEqual([{ id: 'amount', desc: false }]);
    expect(query.density).toBe('compact');
    expect(query.hiddenColumnIds).toContain('status');
  });

  it('toggles hidden columns', () => {
    const query = makeQuery();
    expect(query.hiddenColumnIds).toEqual(['note']);
    query.toggleHiddenColumn('note');
    expect(query.hiddenColumnIds).toEqual([]);
    query.toggleHiddenColumn('status');
    expect(query.hiddenColumnIds).toEqual(['status']);
  });

  it('reports one page with no rows, matching PaginationBar', () => {
    const query = makeQuery();
    query.search = 'no-such-row';
    expect(query.totalCount).toBe(0);
    expect(query.pageCount).toBe(1);
    expect(query.currentPageIndex).toBe(0);
    expect(query.pagedRows).toEqual([]);
  });

  it('drives DataTable hiddenColumns from hiddenColumnIds', () => {
    const query = makeQuery();
    expect(query.hiddenColumnIds).toEqual(['note']);
    const visible = columns.filter(
      (column) => !query.hiddenColumnIds.includes(column.id),
    );
    expect(visible.map((column) => column.id)).toEqual([
      'name',
      'category',
      'status',
      'amount',
    ]);
    query.toggleHiddenColumn('note');
    query.toggleHiddenColumn('status');
    const visibleAfter = columns.filter(
      (column) => !query.hiddenColumnIds.includes(column.id),
    );
    expect(visibleAfter.map((column) => column.id)).toEqual([
      'name',
      'category',
      'amount',
      'note',
    ]);
  });

  it('recomputes when a rows getter source changes', () => {
    let data = rows.slice(0, 2);
    const query = createClientTableQuery<Row>({ rows: () => data, columns });
    expect(query.totalCount).toBe(2);
    data = rows;
    expect(query.totalCount).toBe(5);
    expect(ids(query.filteredRows)).toEqual(['r1', 'r2', 'r3', 'r4', 'r5']);
  });
});

describe('formatTableCount', () => {
  it('reads as a range when a total is given, and a total wins over more rows to load', () => {
    expect(formatTableCount({ shown: 10, total: 24 })).toBe('Showing 10 of 24');
    expect(formatTableCount({ shown: 24, total: 24 })).toBe('Showing 24 of 24');
    expect(formatTableCount({ shown: 10, total: 24, hasMore: true })).toBe('Showing 10 of 24');
  });

  it('reads as a loaded count while more rows can load, and as a plain count otherwise', () => {
    expect(formatTableCount({ shown: 10, hasMore: true })).toBe('10 loaded');
    expect(formatTableCount({ shown: 10 })).toBe('10 shown');
    expect(formatTableCount({ shown: 10, hasMore: false })).toBe('10 shown');
    expect(formatTableCount({ shown: 10, total: null })).toBe('10 shown');
    expect(formatTableCount({ shown: 10, total: undefined, hasMore: true })).toBe('10 loaded');
  });

  it('formats the numbers in the given locale', () => {
    expect(formatTableCount({ shown: 1234, total: 56789, locale: 'en-US' })).toBe(
      'Showing 1,234 of 56,789',
    );
    expect(formatTableCount({ shown: 1234, total: 56789, locale: 'de-DE' })).toBe(
      'Showing 1.234 of 56.789',
    );
    expect(formatTableCount({ shown: 1234, hasMore: true, locale: 'en-US' })).toBe('1,234 loaded');
  });

  it('fills every placeholder of a custom template and ignores the templates of the other branches', () => {
    expect(
      formatTableCount({ shown: 10, total: 24, showingOfLabel: '{shown} of {total} ({shown} visible)' }),
    ).toBe('10 of 24 (10 visible)');
    expect(formatTableCount({ shown: 10, hasMore: true, loadedLabel: '{shown} rows loaded so far' })).toBe(
      '10 rows loaded so far',
    );
    expect(formatTableCount({ shown: 10, countLabel: '{shown} rows' })).toBe('10 rows');
    expect(
      formatTableCount({ shown: 10, hasMore: true, countLabel: '{shown} rows', showingOfLabel: '{shown} of {total}' }),
    ).toBe('10 loaded');
    expect(formatTableCount({ shown: 10, total: 24, loadedLabel: '{shown} loaded' })).toBe('Showing 10 of 24');
  });

  it('clamps a total below the shown count up to the shown count', () => {
    expect(formatTableCount({ shown: 20, total: 10 })).toBe('Showing 20 of 20');
    expect(formatTableCount({ shown: 5, total: 0 })).toBe('Showing 5 of 5');
    expect(formatTableCount({ shown: 3, total: -4 })).toBe('Showing 3 of 3');
  });

  it('clamps a negative, fractional or missing shown count, and floors a fractional total', () => {
    expect(formatTableCount({ shown: -5 })).toBe('0 shown');
    expect(formatTableCount({ shown: Number.NaN, total: 10 })).toBe('Showing 0 of 10');
    expect(formatTableCount({ shown: Number.POSITIVE_INFINITY })).toBe('0 shown');
    expect(formatTableCount({ shown: 12.9, total: 24.9 })).toBe('Showing 12 of 24');
    expect(formatTableCount({ shown: 0, hasMore: true })).toBe('0 loaded');
  });

  it('falls back to the loaded or plain reading when the total is not a finite number', () => {
    expect(formatTableCount({ shown: 5, total: Number.NaN })).toBe('5 shown');
    expect(formatTableCount({ shown: 5, total: Number.NaN, hasMore: true })).toBe('5 loaded');
    expect(formatTableCount({ shown: 5, total: Number.POSITIVE_INFINITY })).toBe('5 shown');
  });
});
