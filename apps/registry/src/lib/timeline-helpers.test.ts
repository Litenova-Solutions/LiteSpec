import { describe, expect, it } from 'vitest';
import {
	dayOf,
	firstNewIndexOf,
	groupTimelineByDay,
	sortTimelineEntries,
	type TimelineEntry
} from '#blocks/timeline-helpers.js';

// Expected orders and days come from the instants written in each case, not from the code under test.

const submitted: TimelineEntry = { id: 'e1', at: '2026-12-10T09:30:00+01:00', title: 'Submitted' };
const approved: TimelineEntry = { id: 'e2', at: '2026-12-11T14:05:00+01:00', title: 'Approved' };
const reimbursed: TimelineEntry = { id: 'e3', at: '2026-12-12T08:00:00+01:00', title: 'Reimbursed' };

describe('sortTimelineEntries', () => {
	it('sorts newest first and oldest first by instant', () => {
		const shuffled = [approved, reimbursed, submitted];
		expect(sortTimelineEntries(shuffled, 'newest-first').map((e) => e.id)).toEqual(['e3', 'e2', 'e1']);
		expect(sortTimelineEntries(shuffled, 'oldest-first').map((e) => e.id)).toEqual(['e1', 'e2', 'e3']);
	});

	it('compares instants across offsets, not by their text', () => {
		// 23:30 at +01:00 is 22:30 UTC, which is earlier than 22:45 UTC written with Z.
		const earlier: TimelineEntry = { id: 'a', at: '2026-12-10T23:30:00+01:00', title: 'A' };
		const later: TimelineEntry = { id: 'b', at: '2026-12-10T22:45:00Z', title: 'B' };
		expect(sortTimelineEntries([later, earlier], 'oldest-first').map((e) => e.id)).toEqual(['a', 'b']);
	});

	it('breaks equal instants by id, ascending in both orders', () => {
		const twinB: TimelineEntry = { id: 'b', at: '2026-12-10T09:30:00+01:00', title: 'B' };
		const twinA: TimelineEntry = { id: 'a', at: '2026-12-10T09:30:00+01:00', title: 'A' };
		expect(sortTimelineEntries([twinB, twinA], 'newest-first').map((e) => e.id)).toEqual(['a', 'b']);
		expect(sortTimelineEntries([twinB, twinA], 'oldest-first').map((e) => e.id)).toEqual(['a', 'b']);
	});

	it('returns an empty array for no entries and keeps one entry as it is', () => {
		expect(sortTimelineEntries([], 'newest-first')).toEqual([]);
		expect(sortTimelineEntries([submitted], 'oldest-first')).toEqual([submitted]);
	});

	it('does not change the input array', () => {
		const input = [reimbursed, submitted];
		sortTimelineEntries(input, 'oldest-first');
		expect(input.map((e) => e.id)).toEqual(['e3', 'e1']);
	});

	it('throws a RangeError naming the entry when an instant does not parse', () => {
		const broken: TimelineEntry = { id: 'bad-1', at: 'yesterday', title: 'Broken' };
		expect(() => sortTimelineEntries([submitted, broken], 'newest-first')).toThrow(RangeError);
		expect(() => sortTimelineEntries([submitted, broken], 'newest-first')).toThrow(/bad-1/);
	});
});

describe('dayOf', () => {
	it('reads the day in the offset the instant is written with', () => {
		expect(dayOf('2026-12-10T23:30:00+01:00')).toBe('2026-12-10');
		expect(dayOf('2026-12-11T00:00:00+01:00')).toBe('2026-12-11');
	});

	it('throws a RangeError for text that starts with no date', () => {
		expect(() => dayOf('10 Dec 2026 09:30')).toThrow(RangeError);
	});
});

describe('groupTimelineByDay', () => {
	it('groups entries of one day together and keeps the draw order', () => {
		const groups = groupTimelineByDay([reimbursed, approved, submitted]);
		expect(groups.map((g) => g.day)).toEqual(['2026-12-12', '2026-12-11', '2026-12-10']);
		expect(groups.map((g) => g.entries.length)).toEqual([1, 1, 1]);
	});

	it('puts entries on either side of midnight in their own days', () => {
		const lateDec10: TimelineEntry = { id: 'm1', at: '2026-12-10T23:59:00+01:00', title: 'Late' };
		const earlyDec11: TimelineEntry = { id: 'm2', at: '2026-12-11T00:01:00+01:00', title: 'Early' };
		const groups = groupTimelineByDay([earlyDec11, lateDec10]);
		expect(groups.map((g) => g.day)).toEqual(['2026-12-11', '2026-12-10']);
	});

	it('groups two entries on one day into one group', () => {
		const sameDay: TimelineEntry = { id: 's', at: '2026-12-10T17:00:00+01:00', title: 'Same day' };
		const groups = groupTimelineByDay([sameDay, submitted]);
		expect(groups).toHaveLength(1);
		expect(groups[0]?.entries.map((e) => e.id)).toEqual(['s', 'e1']);
	});

	it('returns no groups for no entries', () => {
		expect(groupTimelineByDay([])).toEqual([]);
	});
});

describe('firstNewIndexOf', () => {
	const drawn = new Set(['e3', 'e2']);

	it('returns the index of the first entry not drawn before', () => {
		expect(firstNewIndexOf(['e3', 'e2', 'e1', 'e0'], drawn)).toBe(2);
	});

	it('returns the first index when every entry is new', () => {
		expect(firstNewIndexOf(['e9', 'e8'], drawn)).toBe(0);
	});

	it('returns -1 when no entry is new, or when there are no entries', () => {
		expect(firstNewIndexOf(['e3', 'e2'], drawn)).toBe(-1);
		expect(firstNewIndexOf([], drawn)).toBe(-1);
	});
});
