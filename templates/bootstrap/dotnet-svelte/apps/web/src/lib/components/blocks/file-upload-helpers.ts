// Pure helpers of the FileUpload item: the checks a chosen file passes before it uploads, the size of a rule as a number and a unit,
// the status of one upload, the quarter of progress that is announced, and the notice that offers Undo after a removal.
// The item draws them; a route never calls them.

/** The file the record already holds. `id` and `url` come from the consumer's upload function. */
export interface UploadedFile {
	name: string;
	size: number;
	type: string;
	id?: string | undefined;
	url?: string | undefined;
}

/** What a file must be. `accept` holds media types (`application/pdf`), wildcards (`image/*`) and extensions (`.pdf`). An empty list accepts any type. */
export interface UploadRules {
	accept: readonly string[];
	maxBytes: number;
	minBytes?: number | undefined;
}

export type FileRefusalCode = 'wrong-type' | 'too-large' | 'empty' | 'too-small';

export type FileCheck = { ok: true } | { ok: false; code: FileRefusalCode };

export type SizeUnit = 'B' | 'KB' | 'MB' | 'GB';

export interface SizeText {
	value: number;
	unit: SizeUnit;
}

// One entry of the accept list matches when it names the file's extension, its media type exactly, or its type family with a wildcard.
function entryMatches(name: string, type: string, entry: string): boolean {
	const wanted = entry.trim().toLowerCase();
	if (wanted === '') return false;
	if (wanted.startsWith('.')) return name.toLowerCase().endsWith(wanted);
	if (wanted.endsWith('/*')) return type.startsWith(wanted.slice(0, -1));
	return type === wanted;
}

/**
 * The first check a file fails, in this order: its type, then an empty file, then the minimum size, then the maximum size.
 * A file exactly at `maxBytes` passes; one byte more fails. A missing type matches only extension entries.
 */
export function validateFile(
	file: { name: string; type?: string | undefined; size: number },
	rules: UploadRules
): FileCheck {
	const type = (file.type ?? '').trim().toLowerCase();
	const typeAllowed =
		rules.accept.length === 0 || rules.accept.some((entry) => entryMatches(file.name, type, entry));
	if (!typeAllowed) return { ok: false, code: 'wrong-type' };
	if (file.size === 0) return { ok: false, code: 'empty' };
	if (rules.minBytes !== undefined && file.size < rules.minBytes) return { ok: false, code: 'too-small' };
	if (file.size > rules.maxBytes) return { ok: false, code: 'too-large' };
	return { ok: true };
}

/** The value of the `accept` attribute of the file input, or undefined when the rules accept any type. */
export function acceptAttribute(accept: readonly string[]): string | undefined {
	return accept.length === 0 ? undefined : accept.join(',');
}

const SIZE_UNITS: readonly SizeUnit[] = ['B', 'KB', 'MB', 'GB'];

// Bytes in a unit, rounded to one decimal place. Bytes are whole.
function scaled(bytes: number, index: number): number {
	if (index === 0) return bytes;
	return Math.round((bytes / 1024 ** index) * 10) / 10;
}

/**
 * A byte count in base 1024 with the largest unit that keeps it under 1024 after rounding, so 1048575 bytes reads as 1 MB.
 * The unit name comes from the item's labels; this helper returns the unit code only.
 */
export function sizeText(bytes: number): SizeText {
	let index = 0;
	while (index < SIZE_UNITS.length - 1 && scaled(bytes, index) >= 1024) index++;
	return { value: scaled(bytes, index), unit: SIZE_UNITS[index] ?? 'GB' };
}

export type UploadStatus =
	| { kind: 'idle' }
	| { kind: 'uploading'; progress: number }
	| { kind: 'done' }
	| { kind: 'failed'; code: 'upload-failed' };

export type UploadEvent =
	| { type: 'start' }
	| { type: 'progress'; fraction: number }
	| { type: 'succeed' }
	| { type: 'fail' }
	| { type: 'cancel' }
	| { type: 'remove' };

function clampFraction(fraction: number): number {
	return Math.min(1, Math.max(0, fraction));
}

/**
 * The next status of one upload. Start begins an upload from idle, done or failed. Progress only rises while uploading.
 * Succeed and fail end an upload; cancel returns it to idle, and remove clears it from any status.
 * An event that does not apply to the current status leaves it as it is.
 */
export function nextUploadStatus(current: UploadStatus, event: UploadEvent): UploadStatus {
	switch (event.type) {
		case 'start':
			return current.kind === 'uploading' ? current : { kind: 'uploading', progress: 0 };
		case 'progress': {
			if (current.kind !== 'uploading' || !Number.isFinite(event.fraction)) return current;
			return { kind: 'uploading', progress: Math.max(current.progress, clampFraction(event.fraction)) };
		}
		case 'succeed':
			return current.kind === 'uploading' ? { kind: 'done' } : current;
		case 'fail':
			return current.kind === 'uploading' ? { kind: 'failed', code: 'upload-failed' } : current;
		case 'cancel':
			return current.kind === 'uploading' ? { kind: 'idle' } : current;
		case 'remove':
			return { kind: 'idle' };
	}
}

/** The quarter of an upload's progress: 0 to 4, where 4 is the whole file. */
export function progressQuarter(fraction: number): 0 | 1 | 2 | 3 | 4 {
	if (!Number.isFinite(fraction)) return 0;
	return Math.min(4, Math.floor(clampFraction(fraction) * 4)) as 0 | 1 | 2 | 3 | 4;
}

/**
 * The quarter to announce for a progress fraction, or undefined. Only 25, 50 and 75 percent are announced, once each, so a
 * screen reader does not read every tick. A jump past several quarters announces the last one it passed.
 */
export function announcedQuarter(lastAnnounced: number, fraction: number): 1 | 2 | 3 | undefined {
	const quarter = progressQuarter(fraction);
	if (quarter === 1 || quarter === 2 || quarter === 3) {
		return quarter > lastAnnounced ? quarter : undefined;
	}
	return undefined;
}

export type RemovalNotice = { kind: 'none' } | { kind: 'removed'; file: UploadedFile };

export type RemovalEvent =
	| { type: 'remove'; file: UploadedFile | null }
	| { type: 'undo' }
	| { type: 'dismiss' };

/**
 * The removal notice with its Undo. Removing a file that is held shows the notice; removing nothing shows none.
 * Undo and dismiss clear it. Choosing a new file also dismisses it, so an old Undo never restores over a new file.
 */
export function nextRemovalNotice(current: RemovalNotice, event: RemovalEvent): RemovalNotice {
	switch (event.type) {
		case 'remove':
			return event.file === null ? current : { kind: 'removed', file: event.file };
		case 'undo':
		case 'dismiss':
			return { kind: 'none' };
	}
}

/** The file Undo restores, or null when no removal can be undone. */
export function undoValue(notice: RemovalNotice): UploadedFile | null {
	return notice.kind === 'removed' ? notice.file : null;
}
