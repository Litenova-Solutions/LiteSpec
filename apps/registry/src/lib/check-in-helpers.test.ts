import { describe, expect, it } from 'vitest';
import {
	dropEntry,
	enqueueEntry,
	isScanSupported,
	normalizeCode,
	syncSummaryOf,
	type PendingEntry,
	type SyncState
} from '#blocks/check-in-helpers.js';

function entry(id: string, code: string): PendingEntry {
	return { id, code, at: '2026-12-13T09:00:00Z' };
}

describe('normalizeCode', () => {
	it('makes a scanned code and a typed code equal: inner whitespace and line ends go, ASCII letters are upper-cased', () => {
		expect(normalizeCode(' ab 12\n')).toBe('AB12');
		expect(normalizeCode('AB12')).toBe(normalizeCode(' ab 12\n'));
	});

	it('keeps the digits and the hyphen of a code', () => {
		expect(normalizeCode('lb-1042')).toBe('LB-1042');
	});

	it('gives an empty text for whitespace alone', () => {
		expect(normalizeCode('')).toBe('');
		expect(normalizeCode(' \t\n ')).toBe('');
	});
});

describe('enqueueEntry', () => {
	it('adds a new code at the end and keeps the order of the queue', () => {
		const first = enqueueEntry([], entry('a', 'LB1042'));
		const second = enqueueEntry(first, entry('b', 'LB2210'));
		expect(second.map((item) => item.id)).toEqual(['a', 'b']);
	});

	it('refuses a code already pending in its normalized form and returns the same queue', () => {
		const queue = enqueueEntry([], entry('a', 'LB1042'));
		const again = enqueueEntry(queue, entry('b', ' lb 1042\n'));
		expect(again).toBe(queue);
		expect(again).toHaveLength(1);
	});

	it('keeps a different code, even one that differs only in its last character', () => {
		const queue = enqueueEntry([], entry('a', 'LB1042'));
		expect(enqueueEntry(queue, entry('b', 'LB1043'))).toHaveLength(2);
	});
});

describe('dropEntry', () => {
	it('removes the entry with the id and keeps the order of the others', () => {
		const queue = [entry('a', 'LB1'), entry('b', 'LB2'), entry('c', 'LB3')];
		expect(dropEntry(queue, 'b').map((item) => item.id)).toEqual(['a', 'c']);
	});

	it('leaves the queue as it is for an unknown id', () => {
		const queue = [entry('a', 'LB1')];
		expect(dropEntry(queue, 'missing')).toEqual(queue);
	});
});

describe('syncSummaryOf', () => {
	const queue = [entry('a', 'LB1'), entry('b', 'LB2'), entry('c', 'LB3')];
	const noFailures: string[] = [];
	const someFailures = ['a'];

	// Each combination of offline, syncing and failed, with the state the precedence gives it:
	// failed over syncing, syncing over offline, offline over online.
	const table: [boolean, boolean, string[], SyncState][] = [
		[true, false, noFailures, 'online'],
		[false, false, noFailures, 'offline'],
		[true, true, noFailures, 'syncing'],
		[false, true, noFailures, 'syncing'],
		[true, false, someFailures, 'failed'],
		[false, false, someFailures, 'failed'],
		[true, true, someFailures, 'failed'],
		[false, true, someFailures, 'failed']
	];

	it.each(table)('online %s, syncing %s, failed %j gives %s', (online, syncing, failedIds, state) => {
		expect(syncSummaryOf(queue, online, syncing, failedIds).state).toBe(state);
	});

	it('counts every pending entry, whatever the state', () => {
		expect(syncSummaryOf(queue, true, false, noFailures).pending).toBe(3);
		expect(syncSummaryOf(queue, false, true, someFailures).pending).toBe(3);
	});

	it('counts zero pending for an empty queue', () => {
		expect(syncSummaryOf([], true, false, noFailures)).toEqual({ state: 'online', pending: 0 });
	});
});

describe('isScanSupported', () => {
	it('is false when the global object names no barcode detector', () => {
		expect(isScanSupported({})).toBe(false);
	});

	it('is false when the detector is not a function', () => {
		expect(isScanSupported({ BarcodeDetector: 1 })).toBe(false);
	});

	it('is true when the detector is a function', () => {
		expect(isScanSupported({ BarcodeDetector: function BarcodeDetector() {} })).toBe(true);
	});
});
