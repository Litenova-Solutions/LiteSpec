import { describe, expect, it } from 'vitest';
import { parseCsv, suggestMapping, unmappedRequiredOf, validateRows } from '#blocks/import-helpers.js';
import { SEED_IMPORT_CSV, SEED_IMPORT_TARGETS } from './seed.js';

// Expected values are worked out from the seed text by hand, not read back from the helpers.
const options = { currency: 'EUR', dateFormat: 'dmy' } as const;

describe('the seeded import file', () => {
	const parsed = parseCsv(SEED_IMPORT_CSV);

	it('reads five headers and six data rows, with the semicolon delimiter', () => {
		expect(parsed.headers).toEqual(['Omschrijving', 'Bedrag', 'Datum', 'Categorie', 'Bon']);
		expect(parsed.rows).toHaveLength(6);
	});

	it('keeps the line break inside the quoted description', () => {
		expect(parsed.rows[1]?.[0]).toBe('Trein naar Porto\nretour, tweede klas');
		expect(parsed.rows[1]?.[1]).toBe('39.90');
	});

	it('suggests the column of each target by its Dutch header', () => {
		expect(suggestMapping(parsed.headers, SEED_IMPORT_TARGETS)).toEqual({
			description: 0,
			amount: 1,
			spentOn: 2,
			category: 3,
			receipt: 4
		});
	});

	it('counts the three planted row errors and no others', () => {
		const mapping = suggestMapping(parsed.headers, SEED_IMPORT_TARGETS);
		expect(validateRows(parsed.rows, mapping, SEED_IMPORT_TARGETS, options)).toEqual([
			{ rowIndex: 3, field: 'amount', code: 'too-many-decimals' },
			{ rowIndex: 4, field: 'spentOn', code: 'invalid-date' },
			{ rowIndex: 5, field: 'category', code: 'not-a-choice' }
		]);
	});

	it('lists no unmapped required column when every header matches', () => {
		const mapping = suggestMapping(parsed.headers, SEED_IMPORT_TARGETS);
		expect(unmappedRequiredOf(SEED_IMPORT_TARGETS, mapping)).toEqual([]);
	});
});

describe('the import checks around the seed', () => {
	it('names the required column that has no header in the file', () => {
		const headers = ['Omschrijving', 'Datum'];
		const mapping = suggestMapping(headers, SEED_IMPORT_TARGETS);
		expect(unmappedRequiredOf(SEED_IMPORT_TARGETS, mapping)).toEqual(['amount']);
	});

	it('reads an empty file as no header and no row', () => {
		expect(parseCsv('')).toEqual({ headers: [], rows: [] });
	});

	it('refuses a quoted field that never closes', () => {
		expect(() => parseCsv('Omschrijving;Bedrag\n"Trein;39.90')).toThrow(RangeError);
	});
});
