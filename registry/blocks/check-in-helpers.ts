// Pure helpers of the CheckInPanel and SyncStatus items: the closed outcome of a door check, the pending queue of work done offline, the sync summary and the normalized code a scanned and a typed code compare by.
// The helpers read no clock and no network: the caller passes the online flag, the syncing flag and the failed ids.

/** The outcome of one lookup. Each kind is one reading the door desk acts on, so a kind is never shown as another. */
export type CheckInOutcome =
	| { kind: 'admitted'; name: string; detail?: string | undefined }
	| { kind: 'already-admitted'; at: string; by?: string | undefined }
	| { kind: 'not-found' }
	| { kind: 'refused'; reason: string; code: string }
	| { kind: 'failed' };

/** What the panel draws as its result: a lookup outcome, or a code queued while the desk is offline. A queued code is not an admission. */
export type CheckInResult = CheckInOutcome | { kind: 'queued'; code: string };

/** One check made while offline, waiting for the sync: its id, the code as entered, and the instant it was made. */
export interface PendingEntry {
	id: string;
	code: string;
	at: string;
}

/** The state of the sync line, by precedence: failed over syncing over offline over online. */
export type SyncState = 'online' | 'offline' | 'syncing' | 'failed';

export interface SyncSummary {
	state: SyncState;
	pending: number;
}

/**
 * The form a code is compared by: inner whitespace removed and ASCII letters upper-cased, so a scanned code and a typed one with a space or a lower-case letter match.
 * @param text the code as entered or scanned.
 * @returns the normalized code, empty when the text holds nothing but whitespace.
 */
export function normalizeCode(text: string): string {
	return text.replace(/\s+/g, '').replace(/[a-z]/g, (letter) => letter.toUpperCase());
}

/**
 * Adds an entry to the pending queue in its order. A code already pending (by its normalized form) is refused: the same queue comes back.
 * @param queue the pending entries in the order they were made.
 * @param entry the entry to add at the end.
 * @returns the queue with the entry at its end, or the same queue when the code is already pending.
 */
export function enqueueEntry(queue: readonly PendingEntry[], entry: PendingEntry): readonly PendingEntry[] {
	const code = normalizeCode(entry.code);
	if (queue.some((pending) => normalizeCode(pending.code) === code)) {
		return queue;
	}
	return [...queue, entry];
}

/**
 * Removes the entry with the id, keeping the order of the others. An unknown id leaves the queue as it is.
 * @param queue the pending entries.
 * @param id the id of the entry to drop.
 * @returns the queue without that entry.
 */
export function dropEntry(queue: readonly PendingEntry[], id: string): readonly PendingEntry[] {
	return queue.filter((entry) => entry.id !== id);
}

/**
 * The sync line of the desk. Failed wins over syncing, syncing over offline and offline over online. Pending counts every queued entry, whatever the state.
 * @param queue the pending entries.
 * @param online whether the desk reaches the server, as the route probes it.
 * @param syncing whether a sync run is in progress.
 * @param failedIds the ids of entries the last sync refused. Any id makes the state failed.
 * @returns the state and the number of pending entries.
 */
export function syncSummaryOf(
	queue: readonly PendingEntry[],
	online: boolean,
	syncing: boolean,
	failedIds: readonly string[]
): SyncSummary {
	const state: SyncState = failedIds.length > 0 ? 'failed' : syncing ? 'syncing' : online ? 'online' : 'offline';
	return { state, pending: queue.length };
}

/**
 * Whether the browser offers the barcode detector, read from the global object the caller passes. A detector that is not a function is absent.
 * @param env the global object, or any object that may name a BarcodeDetector.
 * @returns true only when BarcodeDetector is a function.
 */
export function isScanSupported(env: { BarcodeDetector?: unknown }): boolean {
	return typeof env.BarcodeDetector === 'function';
}
