// Pure helpers of the ImportMapper item: the CSV reader, the suggested column for each target field, the check of each
// cell by its target kind, and the typed preview of the rows. A value is kept as exact text; no cell passes through a number.

import { currencyDigits } from './value-format.js';

/** The kinds a target field can hold. A money field is decimal text with the currency's own decimals. */
export type ImportTargetKind = 'text' | 'integer' | 'decimal' | 'money' | 'date' | 'choice';

/** A field the import fills. Its aliases are other header names that mean the same column. */
export interface TargetField {
	name: string;
	kind: ImportTargetKind;
	required: boolean;
	choices?: readonly string[] | undefined;
	aliases?: readonly string[] | undefined;
}

/** The column of each target: the index of its header in the file, or null when no column is chosen. */
export type ImportMapping = Record<string, number | null>;

/** Why a cell is wrong. One code per cell: the first check that fails. */
export type ImportErrorCode =
	| 'required'
	| 'invalid-integer'
	| 'invalid-decimal'
	| 'invalid-date'
	| 'not-a-choice'
	| 'too-many-decimals';

/** A cell that is wrong, by data row index (0 for the first row after the header) and target name. */
export interface ImportRowError {
	rowIndex: number;
	field: string;
	code: ImportErrorCode;
}

/** The order of day, month and year in a date that is not ISO. ISO YYYY-MM-DD is always accepted. */
export type ImportDateFormat = 'iso' | 'dmy' | 'mdy';

/** Options of the cell checks. The currency sets the decimals of money; without one, money carries two. */
export interface ImportCheckOptions {
	currency?: string | undefined;
	dateFormat?: ImportDateFormat | undefined;
}

/** Options of the CSV reader. The delimiter is detected from the first line when absent. The header row is on by default. */
export interface ParseCsvOptions {
	delimiter?: ',' | ';' | '\t' | undefined;
	header?: boolean | undefined;
}

/** The parsed file. With no header row, headers are the column numbers 1, 2 and so on. */
export interface ParsedCsv {
	headers: string[];
	rows: string[][];
}

/** One row of the preview: its data row index and the typed text of each mapped target. */
export interface ImportPreviewRow {
	rowIndex: number;
	values: Record<string, string>;
}

const delimiters = [',', ';', '\t'] as const;

/**
 * Splits CSV text into records by RFC 4180: quoted fields, doubled quotes inside them, line breaks inside quotes, CRLF or LF line ends, and an optional byte order mark. Blank lines are skipped.
 * @param text the whole file.
 * @param options the delimiter (detected when absent) and whether the first record is a header.
 * @returns the headers and the rows, each row a list of field texts as read.
 * @throws RangeError naming the line where a quoted field opens when the quote never closes.
 */
export function parseCsv(text: string, options: ParseCsvOptions = {}): ParsedCsv {
	const source = text.startsWith('\uFEFF') ? text.slice(1) : text;
	const delimiter = options.delimiter ?? detectDelimiter(source);
	const records: string[][] = [];
	let record: string[] = [];
	let field = '';
	let inQuotes = false;
	let quoteLine = 0;
	let line = 1;
	let fieldStarted = false;
	const endRecord = () => {
		record.push(field);
		if (!(record.length === 1 && record[0] === '' && !fieldStarted)) records.push(record);
		record = [];
		field = '';
		fieldStarted = false;
	};
	for (let index = 0; index < source.length; index += 1) {
		const char = source[index] ?? '';
		if (inQuotes) {
			if (char === '"') {
				if (source[index + 1] === '"') {
					field += '"';
					index += 1;
				} else {
					inQuotes = false;
				}
			} else {
				if (char === '\n') line += 1;
				field += char;
			}
		} else if (char === '"' && field === '') {
			inQuotes = true;
			quoteLine = line;
			fieldStarted = true;
		} else if (char === delimiter) {
			record.push(field);
			field = '';
			fieldStarted = true;
		} else if (char === '\r' && source[index + 1] === '\n') {
			// The LF of a CRLF pair ends the record.
		} else if (char === '\n' || char === '\r') {
			endRecord();
			line += 1;
		} else {
			field += char;
			fieldStarted = true;
		}
	}
	if (inQuotes) throw new RangeError(`quoted field opened on line ${quoteLine} is never closed`);
	if (field !== '' || record.length > 0 || fieldStarted) endRecord();
	if (options.header === false) return { headers: records[0] ? records[0].map((_, index) => String(index + 1)) : [], rows: records };
	const [headerRecord = [], ...rows] = records;
	return { headers: headerRecord, rows };
}

/**
 * The delimiter of a file, from its first line outside quotes: the one of comma, semicolon and tab that occurs most often.
 * @param text the file text.
 * @returns the delimiter. A tie goes to the earlier of comma, semicolon and tab; a line with none is comma.
 */
function detectDelimiter(text: string): ',' | ';' | '\t' {
	const counts = new Map<string, number>(delimiters.map((d) => [d, 0]));
	let inQuotes = false;
	for (const char of text) {
		if (char === '\n' || char === '\r') {
			if (!inQuotes) break;
		}
		if (char === '"') inQuotes = !inQuotes;
		else if (!inQuotes && counts.has(char)) counts.set(char, (counts.get(char) ?? 0) + 1);
	}
	let best: ',' | ';' | '\t' = ',';
	let bestCount = 0;
	for (const d of delimiters) {
		const count = counts.get(d) ?? 0;
		if (count > bestCount) {
			best = d;
			bestCount = count;
		}
	}
	return best;
}

/**
 * A header name in the form matching is done: no accents, no case, and only letters and digits.
 * @param header the header or alias text.
 * @returns the normalized name, such as "Bedrag (EUR)" as "bedrageur".
 */
export function normalizeHeader(header: string): string {
	return header
		.normalize('NFD')
		.replace(/\p{M}/gu, '')
		.toLowerCase()
		.replace(/[^\p{L}\p{N}]/gu, '');
}

/**
 * The column each target takes by its name or an alias. A column is never mapped to two targets: the first target in order that matches it keeps it.
 * @param headers the header names of the file.
 * @param targets the fields the import fills.
 * @returns the index of the matching header for each target, or null when none matches.
 */
export function suggestMapping(headers: readonly string[], targets: readonly TargetField[]): ImportMapping {
	const used = new Set<number>();
	const mapping: ImportMapping = {};
	for (const target of targets) {
		const names = [target.name, ...(target.aliases ?? [])].map(normalizeHeader);
		let found: number | null = null;
		for (let index = 0; index < headers.length && found === null; index += 1) {
			const header = headers[index] ?? '';
			if (!used.has(index) && names.includes(normalizeHeader(header))) found = index;
		}
		if (found !== null) used.add(found);
		mapping[target.name] = found;
	}
	return mapping;
}

const integerText = /^-?\d+$/;
const decimalText = /^-?\d+(?:\.\d+)?$/;
const isoDate = /^(\d{4})-(\d{2})-(\d{2})$/;
const separatedDate = /^(\d{1,2})[-/.](\d{1,2})[-/.](\d{4})$/;

/**
 * Whether year, month and day name a real calendar day, such as 2026-02-28 and not 2026-02-31.
 * @param year the four-digit year.
 * @param month the month, 1 to 12.
 * @param day the day of the month.
 * @returns true for a day that exists.
 */
function isRealDay(year: number, month: number, day: number): boolean {
	if (month < 1 || month > 12 || day < 1) return false;
	const last = new Date(Date.UTC(year, month, 0)).getUTCDate();
	return day <= last;
}

/**
 * Reads a date cell in ISO form, or in the separated form of the file's date format.
 * @param text the cell text, trimmed.
 * @param dateFormat the order of a separated date: dmy or mdy. ISO is always read.
 * @returns the calendar date as YYYY-MM-DD, or null when the text is not a real date.
 */
export function parseDateText(text: string, dateFormat: ImportDateFormat = 'iso'): string | null {
	const iso = isoDate.exec(text);
	if (iso !== null) {
		const [, y, m, d] = iso;
		const year = Number(y);
		const month = Number(m);
		const day = Number(d);
		return isRealDay(year, month, day) ? `${y}-${m}-${d}` : null;
	}
	if (dateFormat === 'iso') return null;
	const separated = separatedDate.exec(text);
	if (separated === null) return null;
	const [, first, second, year] = separated;
	const day = Number(dateFormat === 'dmy' ? first : second);
	const month = Number(dateFormat === 'dmy' ? second : first);
	if (!isRealDay(Number(year), month, day)) return null;
	return `${year}-${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`;
}

/**
 * The check of one cell text against its target. An empty cell is checked only for a required target.
 * @param text the cell text as read.
 * @param target the field the cell fills.
 * @param options the currency and the date format of the file.
 * @returns the code of the first check that fails, or null when the cell is valid.
 */
export function checkCell(text: string, target: TargetField, options: ImportCheckOptions = {}): ImportErrorCode | null {
	const value = text.trim();
	if (value === '') return target.required ? 'required' : null;
	switch (target.kind) {
		case 'text':
			return null;
		case 'integer':
			return integerText.test(value) ? null : 'invalid-integer';
		case 'decimal':
			return decimalText.test(value) ? null : 'invalid-decimal';
		case 'money': {
			if (!decimalText.test(value)) return 'invalid-decimal';
			const fraction = value.split('.')[1] ?? '';
			const digits = options.currency === undefined ? 2 : currencyDigits(options.currency);
			return fraction.length > digits ? 'too-many-decimals' : null;
		}
		case 'date':
			return parseDateText(value, options.dateFormat) === null ? 'invalid-date' : null;
		case 'choice':
			return (target.choices ?? []).includes(value) ? null : 'not-a-choice';
	}
}

/**
 * Checks every mapped cell of every row. A target with no column is not checked here: the mapping is the reason it is missing, and the editor reports it.
 * @param rows the data rows of the file.
 * @param mapping the column of each target.
 * @param targets the fields the import fills.
 * @param options the currency and the date format of the file.
 * @returns one error per wrong cell, in row order then target order.
 */
export function validateRows(
	rows: readonly (readonly string[])[],
	mapping: ImportMapping,
	targets: readonly TargetField[],
	options: ImportCheckOptions = {}
): ImportRowError[] {
	const errors: ImportRowError[] = [];
	rows.forEach((row, rowIndex) => {
		for (const target of targets) {
			const column = mapping[target.name];
			if (column === null || column === undefined) continue;
			const code = checkCell(row[column] ?? '', target, options);
			if (code !== null) errors.push({ rowIndex, field: target.name, code });
		}
	});
	return errors;
}

/**
 * The typed text of a cell: a valid date as ISO, and every other value as its trimmed text, exact and never a number.
 * @param text the cell text as read.
 * @param target the field the cell fills.
 * @param options the date format of the file.
 * @returns the text the commit would store.
 */
function typedTextOf(text: string, target: TargetField, options: ImportCheckOptions): string {
	const value = text.trim();
	if (target.kind === 'date') return parseDateText(value, options.dateFormat) ?? value;
	return value;
}

/**
 * The first rows of the file as the commit would store them, for review.
 * @param rows the data rows of the file.
 * @param mapping the column of each target.
 * @param targets the fields the import fills.
 * @param limit the most rows returned.
 * @param options the date format of the file.
 * @returns the typed text of each mapped target, for the first limit rows.
 */
export function previewOf(
	rows: readonly (readonly string[])[],
	mapping: ImportMapping,
	targets: readonly TargetField[],
	limit: number,
	options: ImportCheckOptions = {}
): ImportPreviewRow[] {
	return rows.slice(0, Math.max(0, limit)).map((row, rowIndex) => {
		const values: Record<string, string> = {};
		for (const target of targets) {
			const column = mapping[target.name];
			if (column === null || column === undefined) continue;
			values[target.name] = typedTextOf(row[column] ?? '', target, options);
		}
		return { rowIndex, values };
	});
}

/**
 * Whether every required target has a column, which is what the review needs before the commit.
 * @param targets the fields the import fills.
 * @param mapping the column of each target.
 * @returns the names of the required targets with no column; an empty list means the mapping is complete.
 */
export function unmappedRequiredOf(targets: readonly TargetField[], mapping: ImportMapping): string[] {
	return targets
		.filter((target) => target.required && (mapping[target.name] === null || mapping[target.name] === undefined))
		.map((target) => target.name);
}
