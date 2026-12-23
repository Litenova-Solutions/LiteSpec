// Pure helpers of the Timeline item: the order of its entries, the day each entry falls on,
// and the entry that receives focus when more entries load.

import type { StatusTone } from './status-tone.js';

/** One immutable fact about a record. `at` is an ISO 8601 instant with an offset. */
export interface TimelineEntry {
	id: string;
	at: string;
	actor?: string | undefined;
	title: string;
	detail?: string | undefined;
	tone?: StatusTone | undefined;
	href?: string | undefined;
}

/** The order the entries draw in. */
export type TimelineOrder = 'newest-first' | 'oldest-first';

/** One calendar day of entries, in the order they draw. */
export interface TimelineDayGroup {
	day: string;
	entries: TimelineEntry[];
}

/**
 * Sorts the entries by their instant. Entries with equal instants sort by id, ascending, in both orders, so the order is the same on every render.
 * @param entries the entries in any order.
 * @param order newest first or oldest first.
 * @returns a new array in the order. The input is not changed.
 * @throws RangeError naming the entry id when an `at` is not an instant that parses.
 */
export function sortTimelineEntries(entries: readonly TimelineEntry[], order: TimelineOrder): TimelineEntry[] {
	const instants = new Map<string, number>();
	for (const entry of entries) {
		const instant = Date.parse(entry.at);
		if (Number.isNaN(instant)) throw new RangeError(`timeline entry ${entry.id} has no valid instant: ${entry.at}`);
		instants.set(entry.id, instant);
	}
	const direction = order === 'newest-first' ? -1 : 1;
	return [...entries].sort((a, b) => {
		const byInstant = ((instants.get(a.id) ?? 0) - (instants.get(b.id) ?? 0)) * direction;
		if (byInstant !== 0) return byInstant;
		return a.id < b.id ? -1 : a.id > b.id ? 1 : 0;
	});
}

/**
 * The calendar day an entry falls on, read in the offset the instant is written with, which is the zone the entry draws in.
 * @param at an ISO 8601 instant such as 2026-12-10T23:30:00+01:00.
 * @returns the calendar date, such as 2026-12-10. Throws a RangeError when the text does not start with a date.
 */
export function dayOf(at: string): string {
	const match = /^(\d{4}-\d{2}-\d{2})T/.exec(at);
	if (match === null || Number.isNaN(Date.parse(at))) throw new RangeError(`timeline instant has no day: ${at}`);
	return match[1] ?? '';
}

/**
 * Groups entries that are next to each other in one calendar day. The input order is kept; a day that returns later forms a second group.
 * @param entries the entries in draw order.
 * @returns one group per run of entries on one day; an empty array for no entries.
 */
export function groupTimelineByDay(entries: readonly TimelineEntry[]): TimelineDayGroup[] {
	const groups: TimelineDayGroup[] = [];
	for (const entry of entries) {
		const day = dayOf(entry.at);
		const last = groups[groups.length - 1];
		if (last !== undefined && last.day === day) last.entries.push(entry);
		else groups.push({ day, entries: [entry] });
	}
	return groups;
}

/**
 * The index of the first entry that was not drawn before, which takes focus after More loads entries.
 * @param ids the ids of the entries in draw order, after loading.
 * @param previousIds the ids drawn before loading.
 * @returns the index of the first id not in previousIds, or -1 when every entry was drawn before.
 */
export function firstNewIndexOf(ids: readonly string[], previousIds: ReadonlySet<string>): number {
	return ids.findIndex((id) => !previousIds.has(id));
}
