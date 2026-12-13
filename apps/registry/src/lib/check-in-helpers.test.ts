import { describe, expect, it } from 'vitest';
import {
	dropEntry,
	enqueueEntry,
	isScanAvailable,
	isScanSupported,
	normalizeCode,
	offlineResultOf,
	statusToneOfOutcomeTone,
	syncSummaryOf,
	type CheckInOutcome,
	type CheckInOutcomeTone,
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

describe('isScanAvailable', () => {
	it('is false with no detector, no assertion and no custom scanner', () => {
		expect(isScanAvailable({})).toBe(false);
		expect(isScanAvailable({}, {})).toBe(false);
		expect(isScanAvailable({}, { scanSupported: false })).toBe(false);
	});

	it('is true when the caller asserts scan support without a detector', () => {
		expect(isScanAvailable({}, { scanSupported: true })).toBe(true);
	});

	it('is true when the caller supplies a custom scanner without a detector', () => {
		expect(isScanAvailable({}, { onScan: () => Promise.resolve(null) })).toBe(true);
	});

	it('is true with a detector and no assertion or custom scanner', () => {
		expect(isScanAvailable({ BarcodeDetector: function BarcodeDetector() {} })).toBe(true);
	});
});

describe('offlineResultOf', () => {
	it('reads queued in queue mode, whatever verdict is passed', () => {
		expect(offlineResultOf('queue', null, 'LB1042')).toEqual({ kind: 'queued', code: 'LB1042' });
		expect(offlineResultOf('queue', 'offline-admitted', 'LB1042')).toEqual({ kind: 'queued', code: 'LB1042' });
		expect(offlineResultOf('queue', 'offline-duplicate', 'LB1042')).toEqual({ kind: 'queued', code: 'LB1042' });
	});

	it('reads the manifest verdict in manifest mode', () => {
		expect(offlineResultOf('manifest', 'offline-admitted', 'LB1042')).toEqual({ kind: 'offline-admitted', code: 'LB1042' });
		expect(offlineResultOf('manifest', 'offline-duplicate', 'LB2210')).toEqual({ kind: 'offline-duplicate', code: 'LB2210' });
	});

	it('stays queued in manifest mode when the manifest gives no verdict', () => {
		expect(offlineResultOf('manifest', null, 'LB9999')).toEqual({ kind: 'queued', code: 'LB9999' });
	});

	it('never reads an offline result as the server admitted kind', () => {
		expect(offlineResultOf('manifest', 'offline-admitted', 'LB1042').kind).not.toBe('admitted');
		expect(offlineResultOf('queue', null, 'LB1042').kind).not.toBe('admitted');
	});
});

describe('statusToneOfOutcomeTone', () => {
	it.each([
		['admitted', 'positive'],
		['refused', 'destructive'],
		['decision', 'caution'],
		['queued', 'info']
	] as const)('tone %s gives status tone %s', (tone, statusTone) => {
		expect(statusToneOfOutcomeTone(tone)).toBe(statusTone);
	});
});

describe('custom outcomes', () => {
	// The resolution the panel applies to a custom outcome: its tone wins, then the
	// route outcomeTone entry for its id, then a decision read. Its word is the
	// words entry for its id, then its detail, then its id.
	function toneFamilyOf(outcome: CheckInOutcome, outcomeTone: Record<string, CheckInOutcomeTone>): CheckInOutcomeTone {
		return outcome.kind === 'custom' ? (outcome.tone ?? outcomeTone[outcome.id] ?? 'decision') : 'decision';
	}

	function wordOf(outcome: CheckInOutcome, words: Record<string, string>): string {
		return outcome.kind === 'custom' ? (words[outcome.id] ?? outcome.detail ?? outcome.id) : outcome.kind;
	}

	const withTone: CheckInOutcome = { kind: 'custom', id: 'id-check-required', tone: 'decision', detail: 'Show photo ID at the desk.' };
	const withoutTone: CheckInOutcome = { kind: 'custom', id: 'wrong-gate' };

	it('carries its id, its tone family and its detail', () => {
		expect(withTone).toEqual({ kind: 'custom', id: 'id-check-required', tone: 'decision', detail: 'Show photo ID at the desk.' });
	});

	it('resolves the stated tone family to its status tone', () => {
		expect(toneFamilyOf(withTone, {})).toBe('decision');
		expect(statusToneOfOutcomeTone(toneFamilyOf(withTone, {}))).toBe('caution');
	});

	it('reads a custom outcome with no tone as a decision', () => {
		expect(withoutTone).toEqual({ kind: 'custom', id: 'wrong-gate' });
		expect(toneFamilyOf(withoutTone, {})).toBe('decision');
		expect(statusToneOfOutcomeTone(toneFamilyOf(withoutTone, {}))).toBe('caution');
	});

	it('lets the route outcomeTone entry for the id set the tone family', () => {
		const outcomeTone: Record<string, CheckInOutcomeTone> = { 'wrong-gate': 'refused', 'id-check-required': 'admitted' };
		expect(toneFamilyOf(withoutTone, outcomeTone)).toBe('refused');
		expect(statusToneOfOutcomeTone(toneFamilyOf(withoutTone, outcomeTone))).toBe('destructive');
		expect(statusToneOfOutcomeTone(toneFamilyOf(withoutTone, outcomeTone))).not.toBe(
			statusToneOfOutcomeTone(toneFamilyOf(withoutTone, {}))
		);
	});

	it('keeps the stated tone ahead of the route outcomeTone entry for the id', () => {
		const outcomeTone: Record<string, CheckInOutcomeTone> = { 'id-check-required': 'admitted' };
		expect(toneFamilyOf(withTone, outcomeTone)).toBe('decision');
		expect(statusToneOfOutcomeTone(toneFamilyOf(withTone, outcomeTone))).toBe('caution');
	});

	it('ignores a route outcomeTone entry held under another id', () => {
		expect(toneFamilyOf(withoutTone, { 'id-check-required': 'refused' })).toBe('decision');
	});

	it('draws the word from the words entry, then the detail, then the id', () => {
		expect(wordOf(withTone, { 'id-check-required': 'Photo ID required' })).toBe('Photo ID required');
		expect(wordOf(withTone, {})).toBe('Show photo ID at the desk.');
		expect(wordOf(withoutTone, {})).toBe('wrong-gate');
		expect(wordOf(withoutTone, { 'wrong-gate': 'Wrong gate' })).toBe('Wrong gate');
	});
});
