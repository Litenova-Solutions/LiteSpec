import { describe, expect, it } from 'vitest';
import {
	documentKindOf,
	isSafeDocumentUrl,
	sizeTextOf,
	zoomIn,
	zoomOut
} from '#blocks/document-viewer-helpers.js';

// Expected values come from the DocumentViewer contract: four image types are drawn as images, SVG is not
// (it can carry script), PDF goes to the object, zoom steps are 25 percent from 50 to 300, and sizes are
// binary (1 KB is 1024 bytes).

const units = { bytes: 'B', kilobytes: 'KB', megabytes: 'MB', gigabytes: 'GB' };

describe('documentKindOf', () => {
	it('draws the four image types as images', () => {
		for (const type of ['image/png', 'image/jpeg', 'image/gif', 'image/webp']) {
			expect(documentKindOf(type), type).toBe('image');
		}
	});

	it('draws application/pdf as a PDF', () => {
		expect(documentKindOf('application/pdf')).toBe('pdf');
	});

	it('does not draw SVG as an image, because SVG can carry script', () => {
		expect(documentKindOf('image/svg+xml')).toBe('file');
	});

	it('draws an unknown type and an empty type as a file', () => {
		expect(documentKindOf('application/vnd.openxmlformats-officedocument.spreadsheetml.sheet')).toBe('file');
		expect(documentKindOf('text/html')).toBe('file');
		expect(documentKindOf('')).toBe('file');
	});

	it('reads the essence of a media type, whatever its case, spaces or parameters', () => {
		expect(documentKindOf('IMAGE/PNG; charset=binary')).toBe('image');
		expect(documentKindOf('  Application/PDF  ')).toBe('pdf');
	});

	it('does not treat a longer type that starts with an image type as an image', () => {
		expect(documentKindOf('image/pngx')).toBe('file');
	});
});

describe('zoomIn and zoomOut', () => {
	it('steps by 25 percent from the fitted size', () => {
		expect(zoomIn(100)).toBe(125);
		expect(zoomOut(100)).toBe(75);
	});

	it('stops at 300 percent going up', () => {
		expect(zoomIn(275)).toBe(300);
		expect(zoomIn(300)).toBe(300);
	});

	it('stops at 50 percent going down', () => {
		expect(zoomOut(75)).toBe(50);
		expect(zoomOut(50)).toBe(50);
	});

	it('steps from the bound when the zoom is outside it', () => {
		expect(zoomIn(40)).toBe(75);
		expect(zoomOut(400)).toBe(275);
	});
});

describe('sizeTextOf', () => {
	it('draws no size when the size is not known', () => {
		expect(sizeTextOf(undefined, units)).toBeNull();
	});

	it('rejects a negative size and a size that is not a number', () => {
		expect(sizeTextOf(-1, units)).toBeNull();
		expect(sizeTextOf(Number.NaN, units)).toBeNull();
	});

	it('draws 0 bytes as bytes', () => {
		expect(sizeTextOf(0, units)).toBe('0 B');
	});

	it('draws 1023 bytes as bytes and 1024 bytes as one kilobyte', () => {
		expect(sizeTextOf(1023, units)).toBe('1023 B');
		expect(sizeTextOf(1024, units)).toBe('1.0 KB');
	});

	it('draws a size that rounds up to the next unit in that unit', () => {
		expect(sizeTextOf(1536, units)).toBe('1.5 KB');
		expect(sizeTextOf(1048575, units)).toBe('1.0 MB');
	});

	it('draws megabytes and gigabytes with one decimal', () => {
		expect(sizeTextOf(3145728, units)).toBe('3.0 MB');
		expect(sizeTextOf(1073741824, units)).toBe('1.0 GB');
	});
});

describe('isSafeDocumentUrl', () => {
	it('accepts web, relative, blob and data addresses', () => {
		expect(isSafeDocumentUrl('https://example.test/receipts/1.png')).toBe(true);
		expect(isSafeDocumentUrl('/receipts/1.png')).toBe(true);
		expect(isSafeDocumentUrl('blob:https://example.test/0f6e')).toBe(true);
		expect(isSafeDocumentUrl('data:application/pdf;base64,AAAA')).toBe(true);
	});

	it('rejects script, file and other schemes', () => {
		expect(isSafeDocumentUrl('javascript:alert(1)')).toBe(false);
		expect(isSafeDocumentUrl('JAVASCRIPT:alert(1)')).toBe(false);
		expect(isSafeDocumentUrl('file:///C:/receipts/1.pdf')).toBe(false);
	});

	it('reads the scheme after control characters and spaces are removed, as a browser does', () => {
		expect(isSafeDocumentUrl('java\tscript:alert(1)')).toBe(false);
		expect(isSafeDocumentUrl('  javascript:alert(1)')).toBe(false);
	});

	it('rejects an empty address', () => {
		expect(isSafeDocumentUrl('')).toBe(false);
		expect(isSafeDocumentUrl('   ')).toBe(false);
	});
});
