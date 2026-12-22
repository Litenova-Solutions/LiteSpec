// Pure helpers of the DocumentViewer item: the kind a media type draws as, the zoom steps of an image,
// the size text of a document, and whether a document address is safe to draw.

/** How a carried document draws: an image, a PDF in an object, or a file card. */
export type DocumentKind = 'image' | 'pdf' | 'file';

/** The image types the viewer draws as an img. SVG is not here: it can carry script. */
export const IMAGE_MEDIA_TYPES: readonly string[] = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];

/** Zoom bounds and step of an image, in percent of the fitted size. */
export const ZOOM_MIN = 50;
export const ZOOM_MAX = 300;
export const ZOOM_STEP = 25;
/** The fitted size: the image fills the frame width. */
export const ZOOM_FIT = 100;

/** Unit names of the size text, supplied by the consumer's labels. */
export interface SizeUnits {
	bytes: string;
	kilobytes: string;
	megabytes: string;
	gigabytes: string;
}

/**
 * The media type without its case, surrounding spaces and parameters.
 * @param mediaType the media type of the document, as the record states it.
 * @returns the lower-case essence, the empty string when there is none.
 */
export function normalizeMediaType(mediaType: string): string {
	return mediaType.split(';')[0]?.trim().toLowerCase() ?? '';
}

/**
 * The kind a document draws as, by its media type.
 * @param mediaType the media type of the document.
 * @returns image for the four image types, pdf for application/pdf, and file for every other type, the empty one included.
 */
export function documentKindOf(mediaType: string): DocumentKind {
	const type = normalizeMediaType(mediaType);
	if (IMAGE_MEDIA_TYPES.includes(type)) return 'image';
	if (type === 'application/pdf') return 'pdf';
	return 'file';
}

/**
 * The next zoom step up. A percent below the minimum steps from the minimum.
 * @param percent the current zoom in percent.
 * @returns the zoom one step up, at most ZOOM_MAX.
 */
export function zoomIn(percent: number): number {
	return Math.min(ZOOM_MAX, Math.max(ZOOM_MIN, percent) + ZOOM_STEP);
}

/**
 * The next zoom step down. A percent above the maximum steps from the maximum.
 * @param percent the current zoom in percent.
 * @returns the zoom one step down, at least ZOOM_MIN.
 */
export function zoomOut(percent: number): number {
	return Math.max(ZOOM_MIN, Math.min(ZOOM_MAX, percent) - ZOOM_STEP);
}

function roundToTenth(value: number): number {
	return Math.round(value * 10) / 10;
}

/**
 * The size of a document as text, in binary units (1 KB is 1024 bytes). Bytes are whole; larger units have one decimal.
 * A size that rounds up to the next unit is drawn in that unit.
 * @param sizeBytes the size of the document in bytes, when the record states it.
 * @param units the unit names of the consumer's labels.
 * @returns the size text, or null when no size is known or the size is negative or not a number.
 */
export function sizeTextOf(sizeBytes: number | undefined, units: SizeUnits): string | null {
	if (sizeBytes === undefined || !Number.isFinite(sizeBytes) || sizeBytes < 0) return null;
	const bytes = Math.round(sizeBytes);
	if (bytes < 1024) return `${bytes} ${units.bytes}`;
	const kilobytes = roundToTenth(bytes / 1024);
	if (kilobytes < 1024) return `${kilobytes.toFixed(1)} ${units.kilobytes}`;
	const megabytes = roundToTenth(bytes / 1024 ** 2);
	if (megabytes < 1024) return `${megabytes.toFixed(1)} ${units.megabytes}`;
	return `${roundToTenth(bytes / 1024 ** 3).toFixed(1)} ${units.gigabytes}`;
}

const SAFE_SCHEMES: readonly string[] = ['http', 'https', 'blob', 'data'];

/**
 * Whether a document address may be drawn or linked. A relative address is safe. An absolute address is safe only for the
 * web, blob and data schemes. Control characters and spaces are removed before the scheme is read, as a browser does.
 * @param url the address of the document.
 * @returns true for a safe address, false for an empty one or one with another scheme, such as javascript or file.
 */
export function isSafeDocumentUrl(url: string): boolean {
	const compact = url.replace(/[\u0000- ]/g, '');
	if (compact === '') return false;
	const scheme = /^([a-zA-Z][a-zA-Z0-9+.-]*):/.exec(compact)?.[1];
	if (scheme === undefined) return true;
	return SAFE_SCHEMES.includes(scheme.toLowerCase());
}
