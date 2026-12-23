// Pure helpers of the ReconciliationMatcher item: suggested pairs between statement lines and ledger entries,
// the exact split and difference of amounts, and the matches the reader accepts.
// Every amount is exact decimal text. A helper never rounds and never uses floating point.

import { compareDecimalText, sumDecimalText, type DecimalText } from './table-helpers.js';

/** One line of a statement: a payment or receipt that the ledger should account for. */
export interface StatementLine {
	id: string;
	/** ISO calendar day, YYYY-MM-DD. */
	date: string;
	reference: string;
	amount: DecimalText;
	currency: string;
}

/** One ledger entry. It holds the same facts as a statement line, and the account it posts to when known. */
export interface LedgerEntry extends StatementLine {
	account?: string | undefined;
}

/** A group of statement lines and ledger entries that the reader accepted. Both sides sum to the same amount. */
export interface Match {
	lineIds: string[];
	entryIds: string[];
}

/** Why a line and an entry are suggested together. */
export type SuggestionReason = 'amount-and-reference' | 'amount-and-date' | 'amount';

/** A suggested pair: one line and one entry with the same currency and exact amount. */
export interface MatchSuggestion {
	lineId: string;
	entryId: string;
	reason: SuggestionReason;
}

export interface SuggestOptions {
	/** The widest gap in days between a line and an entry that still suggest a pair. Defaults to 30. */
	maxDays?: number | undefined;
}

const DECIMAL_TEXT_PATTERN = /^-?\d+(?:\.\d+)?$/;
const DAY_MILLISECONDS = 86_400_000;
const DEFAULT_MAX_DAYS = 30;

function assertDecimal(item: StatementLine): void {
	if (!DECIMAL_TEXT_PATTERN.test(item.amount)) {
		throw new RangeError(`Not an exact decimal amount on ${item.id}: ${item.amount}`);
	}
}

function assertSameCurrency(item: StatementLine, currency: string): void {
	if (item.currency !== currency) {
		throw new RangeError(`Currency ${item.currency} on ${item.id} does not match ${currency}`);
	}
}

function dayNumber(item: StatementLine): number {
	const time = Date.parse(`${item.date}T00:00:00Z`);
	if (!/^\d{4}-\d{2}-\d{2}$/.test(item.date) || Number.isNaN(time)) {
		throw new RangeError(`Not an ISO calendar day on ${item.id}: ${item.date}`);
	}
	return time / DAY_MILLISECONDS;
}

function negateDecimal(amount: DecimalText): DecimalText {
	return amount.startsWith('-') ? amount.slice(1) : `-${amount}`;
}

/**
 * The words of a reference, lower case, split at every character that is not a letter or a digit.
 * @param reference the reference of a line or an entry.
 * @returns the distinct words, in order of first appearance.
 */
export function referenceWords(reference: string): string[] {
	const words = reference
		.toLowerCase()
		.split(/[^\p{L}\p{N}]+/u)
		.filter((word) => word !== '');
	return [...new Set(words)];
}

/**
 * How alike two references are: the words they share, over the words either holds (Jaccard index).
 * @param a the first reference.
 * @param b the second reference.
 * @returns a value from 0 (no word in common, or no words) to 1 (the same words).
 */
export function referenceSimilarity(a: string, b: string): number {
	const left = new Set(referenceWords(a));
	const right = new Set(referenceWords(b));
	const union = new Set([...left, ...right]);
	if (union.size === 0) return 0;
	let shared = 0;
	for (const word of left) {
		if (right.has(word)) shared += 1;
	}
	return shared / union.size;
}

/**
 * Suggests a pair for each statement line where a ledger entry has the same currency and exact amount.
 * Pairs are chosen by the smallest gap in days, then by the most alike references. An entry is suggested for at most one line, and a line for at most one entry.
 * @param lines the statement lines, not yet matched.
 * @param entries the ledger entries, not yet matched.
 * @param options the widest day gap.
 * @returns the suggested pairs, in the order chosen.
 * @throws RangeError when an amount is not exact decimal text, a date is not an ISO day, or maxDays is negative or not whole.
 */
export function suggestMatches(
	lines: readonly StatementLine[],
	entries: readonly LedgerEntry[],
	options: SuggestOptions = {},
): MatchSuggestion[] {
	const maxDays = options.maxDays ?? DEFAULT_MAX_DAYS;
	if (!Number.isInteger(maxDays) || maxDays < 0) {
		throw new RangeError(`maxDays must be a whole number of days from zero: ${maxDays}`);
	}
	for (const item of [...lines, ...entries]) {
		assertDecimal(item);
		dayNumber(item);
	}
	const candidates: { lineId: string; entryId: string; days: number; similarity: number; order: number }[] = [];
	lines.forEach((line, lineIndex) => {
		const lineDay = dayNumber(line);
		entries.forEach((entry, entryIndex) => {
			if (entry.currency !== line.currency) return;
			if (compareDecimalText(entry.amount, line.amount) !== 0) return;
			const days = Math.abs(dayNumber(entry) - lineDay);
			if (days > maxDays) return;
			candidates.push({
				lineId: line.id,
				entryId: entry.id,
				days,
				similarity: referenceSimilarity(line.reference, entry.reference),
				order: lineIndex * entries.length + entryIndex,
			});
		});
	});
	candidates.sort((a, b) => a.days - b.days || b.similarity - a.similarity || a.order - b.order);
	const usedLines = new Set<string>();
	const usedEntries = new Set<string>();
	const suggestions: MatchSuggestion[] = [];
	for (const candidate of candidates) {
		if (usedLines.has(candidate.lineId) || usedEntries.has(candidate.entryId)) continue;
		usedLines.add(candidate.lineId);
		usedEntries.add(candidate.entryId);
		const reason: SuggestionReason =
			candidate.similarity > 0 ? 'amount-and-reference' : candidate.days === 0 ? 'amount-and-date' : 'amount';
		suggestions.push({ lineId: candidate.lineId, entryId: candidate.entryId, reason });
	}
	return suggestions;
}

/**
 * The exact difference between the amounts of statement lines and ledger entries: lines minus entries.
 * @param lines the statement lines.
 * @param entries the ledger entries.
 * @returns the difference as exact decimal text, "0" when they balance and none are given.
 * @throws RangeError when an amount is not exact decimal text, or when the items differ in currency.
 */
export function differenceOf(lines: readonly StatementLine[], entries: readonly LedgerEntry[]): DecimalText {
	const all = [...lines, ...entries];
	const currency = all[0]?.currency;
	for (const item of all) {
		assertDecimal(item);
		if (currency !== undefined) assertSameCurrency(item, currency);
	}
	const lineTotal = sumDecimalText(lines.map((line) => line.amount));
	const entryTotal = sumDecimalText(entries.map((entry) => entry.amount));
	return sumDecimalText([lineTotal, negateDecimal(entryTotal)]);
}

/**
 * Whether one statement line can be split over ledger entries: the entries sum exactly to the line amount.
 * @param line the statement line.
 * @param entries the ledger entries, at least one.
 * @returns true only when there is at least one entry, every entry has the line currency, and the sums are equal.
 * @throws RangeError when an entry has another currency or an amount is not exact decimal text.
 */
export function canSplit(line: StatementLine, entries: readonly LedgerEntry[]): boolean {
	assertDecimal(line);
	for (const entry of entries) {
		assertDecimal(entry);
		assertSameCurrency(entry, line.currency);
	}
	if (entries.length === 0) return false;
	return compareDecimalText(differenceOf([line], entries), '0') === 0;
}

/**
 * Adds a match after checking that it balances and that none of its items is matched already.
 * @param matches the matches so far.
 * @param match the match to add.
 * @param lines every statement line.
 * @param entries every ledger entry.
 * @returns the matches with the new one at the end.
 * @throws RangeError when an id is unknown or matched already, currencies differ, or the sums are not equal.
 */
export function applyMatch(
	matches: readonly Match[],
	match: Match,
	lines: readonly StatementLine[],
	entries: readonly LedgerEntry[],
): Match[] {
	const matchedLines = new Set(matches.flatMap((existing) => existing.lineIds));
	const matchedEntries = new Set(matches.flatMap((existing) => existing.entryIds));
	const chosenLines = match.lineIds.map((id) => {
		const line = lines.find((candidate) => candidate.id === id);
		if (line === undefined) throw new RangeError(`Unknown statement line ${id}`);
		if (matchedLines.has(id)) throw new RangeError(`Statement line ${id} is matched already`);
		return line;
	});
	const chosenEntries = match.entryIds.map((id) => {
		const entry = entries.find((candidate) => candidate.id === id);
		if (entry === undefined) throw new RangeError(`Unknown ledger entry ${id}`);
		if (matchedEntries.has(id)) throw new RangeError(`Ledger entry ${id} is matched already`);
		return entry;
	});
	const currency = chosenLines[0]?.currency ?? chosenEntries[0]?.currency;
	for (const item of [...chosenLines, ...chosenEntries]) {
		assertDecimal(item);
		if (currency !== undefined) assertSameCurrency(item, currency);
	}
	if (compareDecimalText(differenceOf(chosenLines, chosenEntries), '0') !== 0) {
		throw new RangeError('The entries do not sum to the statement line amount');
	}
	return [...matches, { lineIds: [...match.lineIds], entryIds: [...match.entryIds] }];
}

/**
 * Removes the match that holds a statement line, which frees the line and every entry of that match.
 * @param matches the matches so far.
 * @param lineId the id of a matched statement line.
 * @returns the matches without the one that holds the line. The same matches when no match holds it.
 */
export function removeMatch(matches: readonly Match[], lineId: string): Match[] {
	return matches.filter((match) => !match.lineIds.includes(lineId));
}

/**
 * The statement lines and ledger entries that no match holds.
 * @param lines every statement line.
 * @param entries every ledger entry.
 * @param matches the matches so far.
 * @returns the unmatched lines and the unmatched entries, in their given order.
 */
export function unmatchedOf(
	lines: readonly StatementLine[],
	entries: readonly LedgerEntry[],
	matches: readonly Match[],
): { lines: StatementLine[]; entries: LedgerEntry[] } {
	const matchedLines = new Set(matches.flatMap((match) => match.lineIds));
	const matchedEntries = new Set(matches.flatMap((match) => match.entryIds));
	return {
		lines: lines.filter((line) => !matchedLines.has(line.id)),
		entries: entries.filter((entry) => !matchedEntries.has(entry.id)),
	};
}
