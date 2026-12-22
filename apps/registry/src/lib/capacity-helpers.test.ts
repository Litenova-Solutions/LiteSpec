import { describe, expect, it } from 'vitest';
import {
	capacityStateOf,
	capacityToneOf,
	groupEntries,
	meterOf,
	remainingOf,
	segmentsOf,
	sumCapacity,
	type CapacityEntry
} from '#blocks/capacity-helpers.js';

const entry = (used: number, capacity: number, held?: number): CapacityEntry => ({
	id: 'slot',
	label: 'Slot',
	used,
	capacity,
	held
});

describe('capacityStateOf', () => {
	it('reads room left as available below the near-full fraction', () => {
		expect(capacityStateOf(entry(10, 20))).toBe('available');
		expect(capacityStateOf(entry(8, 10))).toBe('available');
	});

	it('reads near-full from exactly nine tenths of the capacity, and not below it', () => {
		expect(capacityStateOf(entry(9, 10))).toBe('near-full');
		expect(capacityStateOf(entry(18, 20))).toBe('near-full');
	});

	it('reads full when used plus held equals the capacity', () => {
		expect(capacityStateOf(entry(20, 20))).toBe('full');
	});

	it('reads over when the used count is above the capacity', () => {
		expect(capacityStateOf(entry(21, 20))).toBe('over');
	});

	it('counts held against the capacity, so a reservation can make an entry near-full or over', () => {
		expect(capacityStateOf(entry(15, 20, 3))).toBe('near-full');
		expect(capacityStateOf(entry(18, 20, 3))).toBe('over');
	});

	it('reads a zero capacity with no use as full', () => {
		expect(capacityStateOf(entry(0, 0))).toBe('full');
	});

	it('uses a given near-full fraction in place of the default', () => {
		expect(capacityStateOf(entry(10, 20), { nearFull: 0.5 })).toBe('near-full');
		expect(capacityStateOf(entry(19, 20), { nearFull: 1 })).toBe('available');
	});

	it('refuses a near-full fraction that is not above zero and at most one', () => {
		expect(() => capacityStateOf(entry(1, 20), { nearFull: 0 })).toThrow(RangeError);
		expect(() => capacityStateOf(entry(1, 20), { nearFull: 1.5 })).toThrow(RangeError);
	});

	it('names the entry when a number is negative, not whole, or a zero capacity holds use', () => {
		expect(() => capacityStateOf(entry(-1, 20))).toThrow(/"slot"/);
		expect(() => capacityStateOf(entry(1.5, 20))).toThrow(RangeError);
		expect(() => capacityStateOf(entry(0, 20, -2))).toThrow(RangeError);
		expect(() => capacityStateOf(entry(1, 0))).toThrow(RangeError);
	});
});

describe('capacityToneOf', () => {
	it('maps each state to its tone', () => {
		expect(capacityToneOf('available')).toBe('neutral');
		expect(capacityToneOf('near-full')).toBe('caution');
		expect(capacityToneOf('full')).toBe('caution');
		expect(capacityToneOf('over')).toBe('destructive');
	});
});

describe('remainingOf', () => {
	it('is the capacity less used and held', () => {
		expect(remainingOf(entry(15, 20, 3))).toBe(2);
	});

	it('never goes below zero, so an over entry has no room left', () => {
		expect(remainingOf(entry(25, 20))).toBe(0);
		expect(remainingOf(entry(0, 0))).toBe(0);
	});
});

describe('segmentsOf', () => {
	it('sums the used and held widths to the rounded share of the bar', () => {
		const widths = segmentsOf(entry(1, 6, 1));
		expect(widths.used + widths.held).toBe(33);
		expect(widths).toEqual({ used: 17, held: 16 });
	});

	it('gives the one leftover percent to the larger remainder', () => {
		expect(segmentsOf(entry(7, 9, 2))).toEqual({ used: 78, held: 22 });
	});

	it('rounds a single third and two thirds to whole percents', () => {
		expect(segmentsOf(entry(1, 3))).toEqual({ used: 33, held: 0 });
		expect(segmentsOf(entry(2, 3))).toEqual({ used: 67, held: 0 });
	});

	it('fills the bar for an over entry and for a full one, with no width past 100', () => {
		expect(segmentsOf(entry(5, 4))).toEqual({ used: 100, held: 0 });
		expect(segmentsOf(entry(4, 4))).toEqual({ used: 100, held: 0 });
	});

	it('draws no width for an empty entry, and rounds a share under half a percent to zero', () => {
		expect(segmentsOf(entry(0, 0))).toEqual({ used: 0, held: 0 });
		expect(segmentsOf(entry(0, 1000, 1))).toEqual({ used: 0, held: 0 });
	});
});

describe('meterOf', () => {
	it('uses the capacity as the maximum and the used count as the value', () => {
		expect(meterOf(entry(5, 20))).toEqual({ value: 5, max: 20 });
	});

	it('keeps the value within the maximum, and uses one as the maximum of a zero capacity', () => {
		expect(meterOf(entry(25, 20))).toEqual({ value: 20, max: 20 });
		expect(meterOf(entry(0, 0))).toEqual({ value: 0, max: 1 });
	});
});

describe('sumCapacity', () => {
	it('adds used, held and capacity over every entry', () => {
		expect(sumCapacity([entry(3, 10, 1), entry(4, 5)])).toEqual({ used: 7, held: 1, capacity: 15 });
	});

	it('names the first entry that is invalid', () => {
		expect(() => sumCapacity([entry(1, 5), { id: 'bad', label: 'Bad', used: -1, capacity: 5 }])).toThrow(/"bad"/);
	});
});

describe('groupEntries', () => {
	it('groups in the order each group first appears and keeps the entries in order', () => {
		const a = { ...entry(1, 2), id: 'a' };
		const b = { ...entry(1, 2), id: 'b' };
		const c = { ...entry(1, 2), id: 'c' };
		const groups = groupEntries([a, b, c], (item) => (item.id === 'b' ? 'rooms' : 'budget'));
		expect(groups.map((group) => group.key)).toEqual(['budget', 'rooms']);
		expect(groups[0]?.entries.map((item) => item.id)).toEqual(['a', 'c']);
		expect(groups[1]?.entries.map((item) => item.id)).toEqual(['b']);
	});

	it('returns no groups for no entries', () => {
		expect(groupEntries([], () => 'any')).toEqual([]);
	});
});
