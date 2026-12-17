import { describe, expect, it } from 'vitest';
import {
	acceptAttribute,
	announcedQuarter,
	nextRemovalNotice,
	nextUploadStatus,
	progressQuarter,
	sizeText,
	undoValue,
	validateFile,
	type RemovalNotice,
	type UploadEvent,
	type UploadStatus,
	type UploadRules
} from '#blocks/file-upload-helpers.js';

const MB = 1024 * 1024;
const pdfOnly: UploadRules = { accept: ['application/pdf', '.pdf'], maxBytes: 5 * MB };
const anyImage: UploadRules = { accept: ['image/*'], maxBytes: 5 * MB };

describe('validateFile type matching', () => {
	it('accepts a media type listed in accept (positive)', () => {
		expect(validateFile({ name: 'scan.bin', type: 'application/pdf', size: 10 }, pdfOnly)).toEqual({ ok: true });
	});

	it('refuses a type that no entry names (negative)', () => {
		expect(validateFile({ name: 'run.exe', type: 'application/x-msdownload', size: 10 }, pdfOnly)).toEqual({
			ok: false,
			code: 'wrong-type'
		});
	});

	it('accepts an extension in upper case against a lower-case entry', () => {
		expect(validateFile({ name: 'REPORT.PDF', type: '', size: 10 }, pdfOnly)).toEqual({ ok: true });
	});

	it('accepts any subtype of a wildcard type', () => {
		expect(validateFile({ name: 'a.png', type: 'image/png', size: 10 }, anyImage)).toEqual({ ok: true });
		expect(validateFile({ name: 'a.webp', type: 'image/webp', size: 10 }, anyImage)).toEqual({ ok: true });
	});

	it('refuses a wildcard type from another family (negative)', () => {
		expect(validateFile({ name: 'a.pdf', type: 'application/pdf', size: 10 }, anyImage)).toEqual({
			ok: false,
			code: 'wrong-type'
		});
	});

	it('refuses a name with no extension against a .pdf entry (boundary)', () => {
		expect(validateFile({ name: 'report', type: '', size: 10 }, pdfOnly)).toEqual({ ok: false, code: 'wrong-type' });
	});

	it('accepts a file with no type when its extension is listed (boundary)', () => {
		expect(validateFile({ name: 'report.pdf', size: 10 }, pdfOnly)).toEqual({ ok: true });
	});

	it('refuses a file with no type and no listed extension (negative)', () => {
		expect(validateFile({ name: 'report.docx', size: 10 }, pdfOnly)).toEqual({ ok: false, code: 'wrong-type' });
	});

	it('accepts any type when accept is empty', () => {
		expect(validateFile({ name: 'x.exe', type: 'application/x-msdownload', size: 10 }, { accept: [], maxBytes: MB })).toEqual({
			ok: true
		});
	});
});

describe('validateFile size', () => {
	const rules: UploadRules = { accept: [], maxBytes: 1000, minBytes: 10 };

	it('accepts a file exactly at maxBytes (boundary)', () => {
		expect(validateFile({ name: 'a', type: 'x/y', size: 1000 }, rules)).toEqual({ ok: true });
	});

	it('refuses a file one byte over maxBytes (boundary)', () => {
		expect(validateFile({ name: 'a', type: 'x/y', size: 1001 }, rules)).toEqual({ ok: false, code: 'too-large' });
	});

	it('refuses a zero-byte file as empty (boundary)', () => {
		expect(validateFile({ name: 'a', type: 'x/y', size: 0 }, { accept: [], maxBytes: 1000 })).toEqual({
			ok: false,
			code: 'empty'
		});
	});

	it('accepts a file exactly at minBytes and refuses one byte under it (boundary)', () => {
		expect(validateFile({ name: 'a', type: 'x/y', size: 10 }, rules)).toEqual({ ok: true });
		expect(validateFile({ name: 'a', type: 'x/y', size: 9 }, rules)).toEqual({ ok: false, code: 'too-small' });
	});

	it('checks the type before the size, so a wrong type of any size is wrong-type (negative)', () => {
		expect(validateFile({ name: 'a.exe', type: 'x/y', size: 5000 }, pdfOnly)).toEqual({ ok: false, code: 'wrong-type' });
	});

	it('refuses an empty file before a too-small one (order)', () => {
		expect(validateFile({ name: 'a', type: 'x/y', size: 0 }, rules)).toEqual({ ok: false, code: 'empty' });
	});
});

describe('acceptAttribute', () => {
	it('joins the entries with commas (positive)', () => {
		expect(acceptAttribute(['application/pdf', '.pdf', 'image/*'])).toBe('application/pdf,.pdf,image/*');
	});

	it('draws no attribute when the list is empty (boundary)', () => {
		expect(acceptAttribute([])).toBeUndefined();
	});
});

describe('sizeText', () => {
	it('keeps 1023 bytes in bytes (boundary)', () => {
		expect(sizeText(1023)).toEqual({ value: 1023, unit: 'B' });
	});

	it('reads 1024 bytes as 1 KB (boundary)', () => {
		expect(sizeText(1024)).toEqual({ value: 1, unit: 'KB' });
	});

	it('reads 1048576 bytes as 1 MB (boundary)', () => {
		expect(sizeText(1048576)).toEqual({ value: 1, unit: 'MB' });
	});

	it('promotes 1048575 bytes to 1 MB instead of 1024 KB (negative rounding case)', () => {
		expect(sizeText(1048575)).toEqual({ value: 1, unit: 'MB' });
	});

	it('reads 1536 bytes as 1.5 KB (positive)', () => {
		expect(sizeText(1536)).toEqual({ value: 1.5, unit: 'KB' });
	});

	it('reads two gigabytes in GB (positive)', () => {
		expect(sizeText(2 * 1024 ** 3)).toEqual({ value: 2, unit: 'GB' });
	});

	it('reads zero bytes as zero B (boundary)', () => {
		expect(sizeText(0)).toEqual({ value: 0, unit: 'B' });
	});
});

describe('nextUploadStatus', () => {
	const idle: UploadStatus = { kind: 'idle' };
	const uploading = (progress: number): UploadStatus => ({ kind: 'uploading', progress });
	const done: UploadStatus = { kind: 'done' };
	const failed: UploadStatus = { kind: 'failed', code: 'upload-failed' };

	const table: Array<[string, UploadStatus, UploadEvent, UploadStatus]> = [
		['idle starts an upload at zero', idle, { type: 'start' }, uploading(0)],
		['done starts a new upload', done, { type: 'start' }, uploading(0)],
		['failed starts a new upload', failed, { type: 'start' }, uploading(0)],
		['uploading ignores a second start', uploading(0.5), { type: 'start' }, uploading(0.5)],
		['progress moves an upload forward', uploading(0.25), { type: 'progress', fraction: 0.5 }, uploading(0.5)],
		['progress never moves backwards', uploading(0.6), { type: 'progress', fraction: 0.4 }, uploading(0.6)],
		['progress clamps above one', uploading(0.5), { type: 'progress', fraction: 3 }, uploading(1)],
		['progress ignores NaN', uploading(0.5), { type: 'progress', fraction: Number.NaN }, uploading(0.5)],
		['progress outside an upload is ignored', idle, { type: 'progress', fraction: 0.5 }, idle],
		['succeed ends an upload', uploading(1), { type: 'succeed' }, done],
		['succeed outside an upload is ignored', idle, { type: 'succeed' }, idle],
		['fail ends an upload with upload-failed', uploading(0.5), { type: 'fail' }, failed],
		['fail outside an upload is ignored', done, { type: 'fail' }, done],
		['cancel returns an upload to idle', uploading(0.5), { type: 'cancel' }, idle],
		['cancel outside an upload is ignored', done, { type: 'cancel' }, done],
		['remove clears a done upload', done, { type: 'remove' }, idle],
		['remove clears a failed upload', failed, { type: 'remove' }, idle],
		['remove stops an upload', uploading(0.5), { type: 'remove' }, idle]
	];

	it.each(table)('%s', (_name, current, event, expected) => {
		expect(nextUploadStatus(current, event)).toEqual(expected);
	});
});

describe('progress announcements', () => {
	it('places each fraction in its quarter, with one as the whole file (boundary)', () => {
		expect(progressQuarter(0)).toBe(0);
		expect(progressQuarter(0.24)).toBe(0);
		expect(progressQuarter(0.25)).toBe(1);
		expect(progressQuarter(0.5)).toBe(2);
		expect(progressQuarter(0.75)).toBe(3);
		expect(progressQuarter(1)).toBe(4);
	});

	it('announces 25, 50 and 75 percent once each (positive)', () => {
		expect(announcedQuarter(0, 0.25)).toBe(1);
		expect(announcedQuarter(1, 0.3)).toBeUndefined();
		expect(announcedQuarter(1, 0.5)).toBe(2);
	});

	it('does not announce the start or the whole file as progress (negative)', () => {
		expect(announcedQuarter(0, 0)).toBeUndefined();
		expect(announcedQuarter(3, 1)).toBeUndefined();
	});

	it('announces the last quarter passed after a jump (boundary)', () => {
		expect(announcedQuarter(0, 0.8)).toBe(3);
	});
});

describe('nextRemovalNotice', () => {
	const file = { name: 'receipt.pdf', size: 2048, type: 'application/pdf' };
	const none: RemovalNotice = { kind: 'none' };
	const removed: RemovalNotice = { kind: 'removed', file };

	it('shows the notice when a held file is removed (positive)', () => {
		expect(nextRemovalNotice(none, { type: 'remove', file })).toEqual(removed);
	});

	it('shows no notice when nothing was held to remove (negative)', () => {
		expect(nextRemovalNotice(none, { type: 'remove', file: null })).toEqual(none);
	});

	it('clears the notice on undo, dismiss, and a removal of nothing kept it (boundary)', () => {
		expect(nextRemovalNotice(removed, { type: 'undo' })).toEqual(none);
		expect(nextRemovalNotice(removed, { type: 'dismiss' })).toEqual(none);
		expect(nextRemovalNotice(removed, { type: 'remove', file: null })).toEqual(removed);
	});

	it('gives back the removed file for undo and nothing without a notice (positive and negative)', () => {
		expect(undoValue(removed)).toEqual(file);
		expect(undoValue(none)).toBeNull();
	});
});
