import { describe, expect, it } from 'vitest';
import {
	applyMatch,
	canSplit,
	differenceOf,
	referenceSimilarity,
	removeMatch,
	suggestMatches,
	unmatchedOf,
	type LedgerEntry,
	type StatementLine
} from '../../../../registry/blocks/reconciliation-helpers.js';

const taxi: StatementLine = { id: 'line-taxi', date: '2026-12-02', reference: 'Taxi airport', amount: '48.90', currency: 'EUR' };
const taxiEntry: LedgerEntry = { id: 'entry-taxi', date: '2026-12-02', reference: 'Airport taxi', amount: '48.90', currency: 'EUR' };
const hotelA: LedgerEntry = { id: 'entry-hotel-1', date: '2026-12-03', reference: 'Hotel night 1', amount: '91.00', currency: 'EUR' };
const hotelB: LedgerEntry = { id: 'entry-hotel-2', date: '2026-12-04', reference: 'Hotel night 2', amount: '91.00', currency: 'EUR' };
const hotel: StatementLine = { id: 'line-hotel', date: '2026-12-03', reference: 'Hotel two nights', amount: '182.00', currency: 'EUR' };

describe('suggestMatches', () => {
	it('pairs a line and an entry with the same currency and exact amount, and gives the reason', () => {
		expect(suggestMatches([taxi], [taxiEntry])).toEqual([
			{ lineId: 'line-taxi', entryId: 'entry-taxi', reason: 'amount-and-reference' }
		]);
	});

	it('suggests nothing for an amount one cent away', () => {
		const near: LedgerEntry = { ...taxiEntry, amount: '48.09' };
		expect(suggestMatches([taxi], [near])).toEqual([]);
	});

	it('suggests nothing across currencies, even for the same amount', () => {
		const usd: StatementLine = { ...taxi, currency: 'USD' };
		expect(suggestMatches([usd], [taxiEntry])).toEqual([]);
	});

	it('keeps a gap of exactly the day limit and drops a gap one day beyond it', () => {
		const onLimit: LedgerEntry = { ...taxiEntry, date: '2026-12-31', reference: 'Stationery' };
		const beyond: LedgerEntry = { ...taxiEntry, date: '2027-01-01', reference: 'Stationery' };
		const base: StatementLine = { ...taxi, date: '2026-12-01' };
		expect(suggestMatches([base], [onLimit])).toEqual([{ lineId: 'line-taxi', entryId: 'entry-taxi', reason: 'amount' }]);
		expect(suggestMatches([base], [beyond])).toEqual([]);
	});

	it('suggests an entry for one line only, with the nearest day first', () => {
		const sameDay: LedgerEntry = { ...taxiEntry, id: 'entry-same-day', reference: 'Stationery' };
		const nextDay: LedgerEntry = { ...taxiEntry, id: 'entry-next-day', date: '2026-12-03', reference: 'Taxi airport' };
		expect(suggestMatches([taxi], [nextDay, sameDay])).toEqual([
			{ lineId: 'line-taxi', entryId: 'entry-same-day', reason: 'amount-and-date' }
		]);
	});

	it('never pairs one entry with two lines', () => {
		const second: StatementLine = { ...taxi, id: 'line-second' };
		const suggestions = suggestMatches([taxi, second], [taxiEntry]);
		expect(suggestions).toHaveLength(1);
		expect(suggestions[0]?.entryId).toBe('entry-taxi');
	});

	it('throws a RangeError naming the id of a non-decimal amount', () => {
		const broken: StatementLine = { ...taxi, id: 'line-broken', amount: 'forty' };
		expect(() => suggestMatches([broken], [taxiEntry])).toThrow(RangeError);
		expect(() => suggestMatches([broken], [taxiEntry])).toThrow(/line-broken/);
	});

	it('throws for a negative day limit', () => {
		expect(() => suggestMatches([taxi], [taxiEntry], { maxDays: -1 })).toThrow(RangeError);
	});
});

describe('referenceSimilarity', () => {
	it('is 1 for the same words in another order and 0 for no shared word', () => {
		expect(referenceSimilarity('Taxi airport', 'Airport taxi')).toBe(1);
		expect(referenceSimilarity('Taxi', 'Hotel')).toBe(0);
	});

	it('is 0 when neither reference has a word', () => {
		expect(referenceSimilarity('', '  ')).toBe(0);
	});
});

describe('canSplit', () => {
	it('is true only when the entries sum exactly to the line amount', () => {
		expect(canSplit(hotel, [hotelA, hotelB])).toBe(true);
		expect(canSplit(hotel, [hotelA, { ...hotelB, amount: '90.99' }])).toBe(false);
	});

	it('is false for no entries', () => {
		expect(canSplit(hotel, [])).toBe(false);
	});

	it('throws naming the entry whose currency differs', () => {
		const usd: LedgerEntry = { ...hotelB, id: 'entry-usd', currency: 'USD' };
		expect(() => canSplit(hotel, [hotelA, usd])).toThrow(/entry-usd/);
	});
});

describe('differenceOf', () => {
	it('is lines minus entries, exact and signed', () => {
		expect(differenceOf([hotel], [hotelA])).toBe('91.00');
		expect(differenceOf([taxi], [{ ...taxiEntry, amount: '50.00' }])).toBe('-1.10');
	});

	it('is zero at the exact balance', () => {
		expect(differenceOf([hotel], [hotelA, hotelB])).toBe('0.00');
	});

	it('throws naming an item of another currency', () => {
		const usd: LedgerEntry = { ...hotelB, id: 'entry-usd', currency: 'USD' };
		expect(() => differenceOf([hotel], [hotelA, usd])).toThrow(/entry-usd/);
	});
});

describe('applyMatch and removeMatch', () => {
	it('adds a balanced match and frees the items it holds through removeMatch', () => {
		const matches = applyMatch([], { lineIds: [hotel.id], entryIds: [hotelA.id, hotelB.id] }, [hotel], [hotelA, hotelB]);
		expect(matches).toEqual([{ lineIds: ['line-hotel'], entryIds: ['entry-hotel-1', 'entry-hotel-2'] }]);
		expect(removeMatch(matches, 'line-hotel')).toEqual([]);
	});

	it('refuses an unbalanced match, naming the sums', () => {
		expect(() => applyMatch([], { lineIds: [hotel.id], entryIds: [hotelA.id] }, [hotel], [hotelA, hotelB])).toThrow(RangeError);
	});

	it('refuses a line that is matched already, and an unknown id by name', () => {
		const matches = applyMatch([], { lineIds: [taxi.id], entryIds: [taxiEntry.id] }, [taxi], [taxiEntry]);
		expect(() => applyMatch(matches, { lineIds: [taxi.id], entryIds: [hotelA.id] }, [taxi], [hotelA])).toThrow(/line-taxi/);
		expect(() => applyMatch([], { lineIds: ['line-missing'], entryIds: [taxiEntry.id] }, [taxi], [taxiEntry])).toThrow(/line-missing/);
	});

	it('leaves the matches as they are when no match holds the line', () => {
		const matches = applyMatch([], { lineIds: [taxi.id], entryIds: [taxiEntry.id] }, [taxi], [taxiEntry]);
		expect(removeMatch(matches, 'line-other')).toEqual(matches);
	});
});

describe('unmatchedOf', () => {
	it('returns the lines and entries that no match holds, in their order', () => {
		const matches = [{ lineIds: [taxi.id], entryIds: [taxiEntry.id] }];
		expect(unmatchedOf([taxi, hotel], [taxiEntry, hotelA], matches)).toEqual({ lines: [hotel], entries: [hotelA] });
	});
});
