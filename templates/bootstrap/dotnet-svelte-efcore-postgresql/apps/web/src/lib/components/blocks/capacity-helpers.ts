// Pure helpers of the CapacityMeter item: the state of an entry against its capacity, the room left in it, the whole-percent widths of its bar, and the grouping of entries.
// The numbers are whole numbers in the unit of the entry (seats, slots, or a budget in minor units). The helpers never round a number the reader sees; only the bar width is a whole percent.

import type { StatusTone } from './status-tone.js';

/** One capacity to draw. Held is a reservation that is not yet used, and it counts against the capacity like use does. */
export interface CapacityEntry {
	id: string;
	label: string;
	used: number;
	capacity: number;
	held?: number | undefined;
}

/** The state of an entry: room left, near the limit, at the limit, or past it. */
export type CapacityState = 'available' | 'near-full' | 'full' | 'over';

/** The share of capacity from which an entry reads near-full. A fraction above 0 and at most 1. */
export interface CapacityThresholds {
	nearFull: number;
}

/** The thresholds an item uses when the consumer gives none: near-full from nine tenths of the capacity. */
export const DEFAULT_CAPACITY_THRESHOLDS: CapacityThresholds = { nearFull: 0.9 };

/** A group of entries under one heading, in the order the group first appears. */
export interface CapacityGroup {
	key: string;
	entries: CapacityEntry[];
}

/** The state tone of each capacity state, from the StatusTone vocabulary. */
const TONE_OF_STATE: Record<CapacityState, StatusTone> = {
	available: 'neutral',
	'near-full': 'caution',
	full: 'caution',
	over: 'destructive'
};

/**
 * Checks an entry before any helper reads it. Every number is a whole number of zero or more, and a zero capacity holds no use.
 * @param entry the capacity to check.
 * @returns the used, held and capacity numbers, with held at zero when the entry names none.
 * @throws RangeError naming the entry when a number is negative or not whole, or when a zero capacity holds use or held.
 */
function checkedNumbersOf(entry: CapacityEntry): { used: number; held: number; capacity: number } {
	const held = entry.held ?? 0;
	const named: [string, number][] = [
		['used', entry.used],
		['held', held],
		['capacity', entry.capacity]
	];
	for (const [name, value] of named) {
		if (!Number.isInteger(value) || value < 0) {
			throw new RangeError(
				`Capacity entry "${entry.id}": ${name} must be a whole number of zero or more, got ${value}.`
			);
		}
	}
	if (entry.capacity === 0 && entry.used + held > 0) {
		throw new RangeError(
			`Capacity entry "${entry.id}": a zero capacity cannot hold use or held, got ${entry.used + held}.`
		);
	}
	return { used: entry.used, held, capacity: entry.capacity };
}

/**
 * The state of an entry. Used plus held decides it: over when above the capacity, full when equal to it, near-full from the threshold fraction of it, and available below that. A zero capacity with no use is full.
 * @param entry the capacity to read.
 * @param thresholds the near-full fraction. Defaults to nine tenths.
 * @returns the state of the entry.
 * @throws RangeError when the entry is invalid (see checkedNumbersOf) or the near-full fraction is not above 0 and at most 1.
 */
export function capacityStateOf(
	entry: CapacityEntry,
	thresholds: CapacityThresholds = DEFAULT_CAPACITY_THRESHOLDS
): CapacityState {
	if (!(thresholds.nearFull > 0 && thresholds.nearFull <= 1)) {
		throw new RangeError(`The near-full fraction must be above 0 and at most 1, got ${thresholds.nearFull}.`);
	}
	const { used, held, capacity } = checkedNumbersOf(entry);
	const total = used + held;
	if (total > capacity) return 'over';
	if (total === capacity) return 'full';
	if (total / capacity >= thresholds.nearFull) return 'near-full';
	return 'available';
}

/**
 * The tone a state draws with.
 * @param state the state of an entry.
 * @returns the StatusTone of the state: neutral for available, caution for near-full and full, destructive for over.
 */
export function capacityToneOf(state: CapacityState): StatusTone {
	return TONE_OF_STATE[state];
}

/**
 * The room left in an entry, never below zero. An over entry has no room left; its state says how far it is over.
 * @param entry the capacity to read.
 * @returns capacity minus used and held, or zero when that is negative.
 * @throws RangeError when the entry is invalid (see checkedNumbersOf).
 */
export function remainingOf(entry: CapacityEntry): number {
	const { used, held, capacity } = checkedNumbersOf(entry);
	return Math.max(0, capacity - used - held);
}

/**
 * The whole-percent widths of the used and held parts of the bar. The bar is the capacity, so a part is its share of used plus held, and the two widths sum to the rounded share of the whole, never above 100. An over entry fills the bar.
 * @param entry the capacity to draw.
 * @returns the width of the used part and of the held part, in whole percents.
 * @throws RangeError when the entry is invalid (see checkedNumbersOf).
 */
export function segmentsOf(entry: CapacityEntry): { used: number; held: number } {
	const { used, held, capacity } = checkedNumbersOf(entry);
	const total = used + held;
	if (total === 0) return { used: 0, held: 0 };
	// A positive total needs a positive capacity: a zero capacity with use is refused above.
	const target = Math.min(100, Math.round((total * 100) / capacity));
	const usedNumerator = used * target;
	const heldNumerator = held * target;
	let usedWidth = Math.floor(usedNumerator / total);
	let heldWidth = Math.floor(heldNumerator / total);
	// The floors fall short of the target by zero or one percent. The one percent goes to the larger remainder, used first on a tie.
	if (target - usedWidth - heldWidth === 1) {
		if (usedNumerator % total >= heldNumerator % total) usedWidth += 1;
		else heldWidth += 1;
	}
	return { used: usedWidth, held: heldWidth };
}

/**
 * The value an accessible meter reports. The value is the used count and never above the maximum, and the maximum is the capacity, or one when the capacity is zero, because a meter needs a maximum above its minimum.
 * @param entry the capacity to draw.
 * @returns the value and the maximum of the meter.
 * @throws RangeError when the entry is invalid (see checkedNumbersOf).
 */
export function meterOf(entry: CapacityEntry): { value: number; max: number } {
	const { used, capacity } = checkedNumbersOf(entry);
	const max = capacity > 0 ? capacity : 1;
	return { value: Math.min(used, max), max };
}

/**
 * The sum of the entries, used for a summary row.
 * @param entries the capacities to add.
 * @returns the summed used, held and capacity.
 * @throws RangeError naming the first entry that is invalid.
 */
export function sumCapacity(entries: readonly CapacityEntry[]): { used: number; held: number; capacity: number } {
	const sum = { used: 0, held: 0, capacity: 0 };
	for (const entry of entries) {
		const numbers = checkedNumbersOf(entry);
		sum.used += numbers.used;
		sum.held += numbers.held;
		sum.capacity += numbers.capacity;
	}
	return sum;
}

/**
 * Groups entries by a key, keeping the entries in their order and the groups in the order they first appear.
 * @param entries the capacities in draw order.
 * @param groupOf the group key of an entry.
 * @returns the groups, each with its entries in draw order.
 */
export function groupEntries(
	entries: readonly CapacityEntry[],
	groupOf: (entry: CapacityEntry) => string
): CapacityGroup[] {
	const groups = new Map<string, CapacityEntry[]>();
	for (const entry of entries) {
		const key = groupOf(entry);
		const list = groups.get(key);
		if (list === undefined) groups.set(key, [entry]);
		else list.push(entry);
	}
	return [...groups].map(([key, list]) => ({ key, entries: list }));
}
