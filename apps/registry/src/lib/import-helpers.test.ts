import { describe, expect, it } from 'vitest';
import {
	checkCell,
	normalizeHeader,
	parseCsv,
	parseDateText,
	previewOf,
	suggestMapping,
	unmappedRequiredOf,
	validateRows,
	type TargetField
} from '#blocks/import-helpers.js';

// Expected values come from RFC 4180 (quoted fields, doubled quotes, line breaks inside quotes, CRLF records, an
// optional header line), from the stated import rules (ISO dates always, dmy or mdy when named, money at the
// currency's own decimals, a column is never mapped to two targets) and from ISO 4217 (JPY has no decimals, EUR two).

const targets: TargetField[] = [
	{ name: 'date', kind: 'date', required: true, aliases: ['Datum', 'Date'] },
	{ name: 'description', kind: 'text', required: true, aliases: ['Omschrijving'] },
	{ name: 'category', kind: 'choice', required: true, choices: ['Travel', 'Meals'], aliases: ['Categorie'] },
	{ name: 'quantity', kind: 'integer', required: false, aliases: ['Aantal'] },
	{ name: 'amount', kind: 'money', required: true, aliases: ['Bedrag'] },
	{ name: 'note', kind: 'text', required: false, aliases: ['Notitie'] }
];

describe('parseCsv', () => {
	it('reads a header row and the rows under it (positive)', () => {
		expect(parseCsv('name,amount\nAva,12\nBo,9')).toEqual({
			headers: ['name', 'amount'],
			rows: [
				['Ava', '12'],
				['Bo', '9']
			]
		});
	});

	it('keeps a comma and a doubled quote inside a quoted field, as RFC 4180 states', () => {
		const parsed = parseCsv('a,b\n"x, y","say ""hi"""');
		expect(parsed.rows).toEqual([['x, y', 'say "hi"']]);
	});

	it('keeps a line break inside a quoted field as part of one record', () => {
		const parsed = parseCsv('a;b\n"line one\nline two";2');
		expect(parsed.rows).toEqual([['line one\nline two', '2']]);
	});

	it('reads CRLF and LF record ends alike, with no empty record at the end', () => {
		expect(parseCsv('a,b\r\n1,2\r\n3,4\r\n').rows).toEqual([
			['1', '2'],
			['3', '4']
		]);
		expect(parseCsv('a,b\n1,2\n').rows).toEqual([['1', '2']]);
	});

	it('removes a byte order mark from the first header', () => {
		expect(parseCsv('\uFEFFDatum;Bedrag\n01-12-2026;9').headers).toEqual(['Datum', 'Bedrag']);
	});

	it('detects a semicolon and a tab delimiter from the first line', () => {
		expect(parseCsv('Datum;Bedrag;Notitie\n1;2;3').headers).toEqual(['Datum', 'Bedrag', 'Notitie']);
		expect(parseCsv('a\tb\n1\t2').rows).toEqual([['1', '2']]);
	});

	it('reads a line with no delimiter as one comma-free field, the comma being the default', () => {
		expect(parseCsv('solo\nvalue')).toEqual({ headers: ['solo'], rows: [['value']] });
	});

	it('skips blank lines between records (boundary)', () => {
		expect(parseCsv('a,b\n\n1,2\n\n').rows).toEqual([['1', '2']]);
	});

	it('numbers the columns when there is no header row', () => {
		expect(parseCsv('1,2\n3,4', { header: false })).toEqual({
			headers: ['1', '2'],
			rows: [
				['1', '2'],
				['3', '4']
			]
		});
	});

	it('returns no headers and no rows for an empty text (boundary)', () => {
		expect(parseCsv('')).toEqual({ headers: [], rows: [] });
	});

	it('throws a RangeError naming the line where an unclosed quote opens (negative)', () => {
		expect(() => parseCsv('a,b\n1,"open')).toThrow(RangeError);
		expect(() => parseCsv('a,b\n1,"open')).toThrow('line 2');
	});
});

describe('normalizeHeader and suggestMapping', () => {
	it('matches a header whatever its case, accents or punctuation', () => {
		expect(normalizeHeader('Bedrag (EUR)')).toBe('bedrageur');
		expect(normalizeHeader('  Caf\u00e9 ')).toBe('cafe');
	});

	it('maps each target to the column its name or an alias names', () => {
		const mapping = suggestMapping(['Datum', 'Omschrijving', 'Categorie', 'Aantal', 'Bedrag'], targets);
		expect(mapping).toEqual({ date: 0, description: 1, category: 2, quantity: 3, amount: 4, note: null });
	});

	it('never maps one column to two targets: the first target in order keeps it (negative)', () => {
		const mapping = suggestMapping(['Amount'], [
			{ name: 'amount', kind: 'money', required: true },
			{ name: 'total', kind: 'money', required: false, aliases: ['Amount'] }
		]);
		expect(mapping).toEqual({ amount: 0, total: null });
	});

	it('maps nothing when no header names the target (negative)', () => {
		expect(suggestMapping(['Foo'], [{ name: 'date', kind: 'date', required: true }])).toEqual({ date: null });
	});
});

describe('parseDateText', () => {
	it('reads an ISO date and refuses a day the month does not have', () => {
		expect(parseDateText('2026-12-01')).toBe('2026-12-01');
		expect(parseDateText('2026-02-31')).toBeNull();
	});

	it('accepts the last day of February in a leap year and refuses it in another year (boundary)', () => {
		expect(parseDateText('2028-02-29')).toBe('2028-02-29');
		expect(parseDateText('2026-02-29')).toBeNull();
	});

	it('reads a day-first date only when the file names dmy, and returns ISO', () => {
		expect(parseDateText('03-12-2026', 'dmy')).toBe('2026-12-03');
		expect(parseDateText('03-12-2026', 'iso')).toBeNull();
		expect(parseDateText('03-12-2026')).toBeNull();
	});

	it('reads a month-first date when the file names mdy', () => {
		expect(parseDateText('12/03/2026', 'mdy')).toBe('2026-12-03');
		expect(parseDateText('12/03/2026', 'dmy')).toBe('2026-03-12');
	});

	it('refuses a month above twelve (negative)', () => {
		expect(parseDateText('2026-13-01')).toBeNull();
		expect(parseDateText('01-13-2026', 'dmy')).toBeNull();
	});
});

describe('checkCell', () => {
	const required = { name: 'amount', kind: 'money', required: true } as const;
	const optional = { name: 'note', kind: 'text', required: false } as const;

	it('flags an empty required cell and passes an empty optional one (boundary)', () => {
		expect(checkCell('  ', required)).toBe('required');
		expect(checkCell('', optional)).toBeNull();
	});

	it('accepts a whole number with a minus sign and refuses a fraction for an integer', () => {
		const integer = { name: 'quantity', kind: 'integer', required: false } as const;
		expect(checkCell('-3', integer)).toBeNull();
		expect(checkCell('3.5', integer)).toBe('invalid-integer');
	});

	it('refuses text that is not decimal text for a money field', () => {
		expect(checkCell('12,50', required)).toBe('invalid-decimal');
		expect(checkCell('abc', required)).toBe('invalid-decimal');
	});

	it('accepts money with the currency own two decimals and refuses a third (boundary and negative)', () => {
		expect(checkCell('42.00', required, { currency: 'EUR' })).toBeNull();
		expect(checkCell('9.000', required, { currency: 'EUR' })).toBe('too-many-decimals');
	});

	it('allows no decimals for a currency that has none, such as JPY', () => {
		expect(checkCell('1200', required, { currency: 'JPY' })).toBeNull();
		expect(checkCell('1200.5', required, { currency: 'JPY' })).toBe('too-many-decimals');
	});

	it('refuses a choice that is not in the list, and the list is exact after trimming', () => {
		const choice = { name: 'category', kind: 'choice', required: true, choices: ['Travel'] } as const;
		expect(checkCell(' Travel ', choice)).toBeNull();
		expect(checkCell('Travelling', choice)).toBe('not-a-choice');
	});
});

describe('validateRows and previewOf', () => {
	const mapping = { date: 0, description: 1, category: 2, quantity: null, amount: 3, note: null };

	it('reports each wrong cell with its row index, field and code, in row order', () => {
		const rows = [
			['2026-12-01', 'Taxi', 'Travel', '42.00'],
			['2026-02-31', 'Hotel', 'Travelling', '9.000']
		];
		expect(validateRows(rows, mapping, targets, { currency: 'EUR' })).toEqual([
			{ rowIndex: 1, field: 'date', code: 'invalid-date' },
			{ rowIndex: 1, field: 'category', code: 'not-a-choice' },
			{ rowIndex: 1, field: 'amount', code: 'too-many-decimals' }
		]);
	});

	it('does not check a target with no column, so no row is flagged for an unmapped field (boundary)', () => {
		expect(validateRows([['x']], { date: null }, [{ name: 'date', kind: 'date', required: true }])).toEqual([]);
	});

	it('returns the preview of the first rows only, as typed text, with a date written as ISO', () => {
		const rows = [
			['03-12-2026', 'A', 'Meals', '1.00'],
			['04-12-2026', 'B', 'Travel', '2.00'],
			['05-12-2026', 'C', 'Travel', '3.00']
		];
		const preview = previewOf(rows, mapping, targets, 2, { dateFormat: 'dmy' });
		expect(preview).toEqual([
			{ rowIndex: 0, values: { date: '2026-12-03', description: 'A', category: 'Meals', amount: '1.00' } },
			{ rowIndex: 1, values: { date: '2026-12-04', description: 'B', category: 'Travel', amount: '2.00' } }
		]);
	});

	it('shows no row at a limit of zero (boundary)', () => {
		expect(previewOf([['x']], mapping, targets, 0)).toEqual([]);
	});
});

describe('unmappedRequiredOf', () => {
	it('names every required target with no column and nothing for a complete mapping', () => {
		expect(unmappedRequiredOf(targets, { date: 0, description: 1, category: null, quantity: null, amount: 2, note: null })).toEqual(['category']);
		expect(unmappedRequiredOf(targets, { date: 0, description: 1, category: 2, quantity: null, amount: 3, note: null })).toEqual([]);
	});
});
