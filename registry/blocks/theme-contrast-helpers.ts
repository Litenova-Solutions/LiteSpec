// Theme contrast guard of the public-surfaces extension. A product runs it before it accepts a tenant's brand
// colors. The colors here are data a tenant supplies, not styles: the guard reads and checks them, and no
// component draws them through this module. The functions are pure and never throw for a color text.

/** A color with its channels as integers 0 to 255 and its alpha as a number 0 to 1. */
export interface Rgba {
	r: number;
	g: number;
	b: number;
	a: number;
}

/** What a color pair carries: text (4.5:1), large text (3:1) or a component or graphic (3:1). */
export type ThemeRole = 'text' | 'large-text' | 'component';

/** The minimum ratio of each role. */
export type ContrastThresholds = Record<ThemeRole, number>;

/** The WCAG 2.2 minimums: 4.5:1 for text and 3:1 for large text and for non-text components. */
export const WCAG_THRESHOLDS: ContrastThresholds = { text: 4.5, 'large-text': 3, component: 3 };

/** One pair a tenant theme sets: a foreground drawn on a background, under the role it carries. */
export interface ThemePair {
	id: string;
	foreground: string;
	background: string;
	role: ThemeRole;
}

/** The result of one pair: its ratio to two places, the minimum of its role and whether it passes. A value that does not parse has ratio 0. */
export interface ThemePairResult {
	id: string;
	ratio: number;
	required: number;
	passes: boolean;
}

/** The results of every pair. passes is true only when every pair passes and there is at least one pair. */
export interface ThemeCheck {
	pairs: ThemePairResult[];
	passes: boolean;
}

const HEX_COLOR = /^#([0-9a-f]{3}|[0-9a-f]{6}|[0-9a-f]{8})$/i;
const WHITE: Rgba = { r: 255, g: 255, b: 255, a: 1 };
const SUGGESTION_STEP = 0.02;
const SUGGESTION_STEPS = 50;

/**
 * Reads a hex color: #rgb, #rrggbb or #rrggbbaa, with the surrounding spaces ignored.
 * @param text the color text a tenant typed.
 * @returns the channels and alpha, or null when the text is not one of those forms.
 */
export function parseColor(text: string): Rgba | null {
	const match = HEX_COLOR.exec(text.trim());
	if (match === null) return null;
	const digits = match[1] ?? '';
	const full = digits.length === 3 ? digits.split('').map((digit) => digit + digit).join('') : digits;
	return {
		r: parseInt(full.slice(0, 2), 16),
		g: parseInt(full.slice(2, 4), 16),
		b: parseInt(full.slice(4, 6), 16),
		a: full.length === 8 ? parseInt(full.slice(6, 8), 16) / 255 : 1
	};
}

// The foreground composited over the background. A background with alpha is first composited over white.
function over(top: Rgba, bottom: Rgba): Rgba {
	const a = top.a;
	return {
		r: top.r * a + bottom.r * (1 - a),
		g: top.g * a + bottom.g * (1 - a),
		b: top.b * a + bottom.b * (1 - a),
		a: 1
	};
}

function opaque(color: Rgba): Rgba {
	return over(color, WHITE);
}

function roundRgb(color: Rgba): Rgba {
	return { r: Math.round(color.r), g: Math.round(color.g), b: Math.round(color.b), a: 1 };
}

// WCAG 2.2 relative luminance of an opaque sRGB color, with the sRGB linearization threshold of 0.04045.
function linear(channel: number): number {
	const value = channel / 255;
	return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4;
}

function luminanceOf(color: Rgba): number {
	return 0.2126 * linear(color.r) + 0.7152 * linear(color.g) + 0.0722 * linear(color.b);
}

// (L1 + 0.05) / (L2 + 0.05) with L1 the lighter color. WCAG does not round it: 4.499 fails 4.5.
function ratioOf(first: Rgba, second: Rgba): number {
	const one = luminanceOf(first);
	const two = luminanceOf(second);
	const lighter = Math.max(one, two);
	const darker = Math.min(one, two);
	return (lighter + 0.05) / (darker + 0.05);
}

// The unrounded ratio of two colors that parse, or null when either does not.
function rawRatioOf(foreground: string, background: string): number | null {
	const back = parseColor(background);
	const front = parseColor(foreground);
	if (back === null || front === null) return null;
	const backdrop = opaque(back);
	return ratioOf(opaque(over(front, backdrop)), backdrop);
}

/**
 * The WCAG contrast ratio of a foreground over a background, shown to two places rounded down so that a value shown as 4.5 never hides a failing pair.
 * @param foreground the text color, with alpha composited over the background first.
 * @param background the background color, composited over white when it has alpha.
 * @returns the ratio from 1 to 21, or 0 when either color does not parse.
 */
export function contrastRatio(foreground: string, background: string): number {
	const raw = rawRatioOf(foreground, background);
	return raw === null ? 0 : Math.floor(raw * 100 + 1e-9) / 100;
}

/**
 * Checks each pair against the minimum of its role.
 * @param pairs the pairs a tenant theme sets.
 * @param thresholds the minimum ratio of each role; each must be a finite number above 0, else a RangeError is thrown.
 * @returns each pair's ratio, minimum and verdict, and the overall verdict. The verdict compares the unrounded ratio, as WCAG does.
 */
export function checkThemePairs(pairs: readonly ThemePair[], thresholds: ContrastThresholds): ThemeCheck {
	for (const role of Object.keys(thresholds) as ThemeRole[]) {
		const minimum = thresholds[role];
		if (!Number.isFinite(minimum) || minimum <= 0) {
			throw new RangeError(`The ${role} minimum must be a number above 0, not ${minimum}`);
		}
	}
	const results = pairs.map((pair) => {
		const required = thresholds[pair.role];
		const raw = rawRatioOf(pair.foreground, pair.background);
		return { id: pair.id, ratio: contrastRatio(pair.foreground, pair.background), required, passes: raw !== null && raw >= required };
	});
	return { pairs: results, passes: results.length > 0 && results.every((result) => result.passes) };
}

function toHsl(color: Rgba): { h: number; s: number; l: number } {
	const r = color.r / 255;
	const g = color.g / 255;
	const b = color.b / 255;
	const max = Math.max(r, g, b);
	const min = Math.min(r, g, b);
	const l = (max + min) / 2;
	if (max === min) return { h: 0, s: 0, l };
	const d = max - min;
	const s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
	let h: number;
	if (max === r) h = (g - b) / d + (g < b ? 6 : 0);
	else if (max === g) h = (b - r) / d + 2;
	else h = (r - g) / d + 4;
	return { h: h / 6, s, l };
}

function hueChannel(p: number, q: number, t: number): number {
	let x = t;
	if (x < 0) x += 1;
	if (x > 1) x -= 1;
	if (x < 1 / 6) return p + (q - p) * 6 * x;
	if (x < 1 / 2) return q;
	if (x < 2 / 3) return p + (q - p) * (2 / 3 - x) * 6;
	return p;
}

function fromHsl(h: number, s: number, l: number): Rgba {
	if (s === 0) return { r: l * 255, g: l * 255, b: l * 255, a: 1 };
	const q = l < 0.5 ? l * (1 + s) : l + s - l * s;
	const p = 2 * l - q;
	return {
		r: hueChannel(p, q, h + 1 / 3) * 255,
		g: hueChannel(p, q, h) * 255,
		b: hueChannel(p, q, h - 1 / 3) * 255,
		a: 1
	};
}

/**
 * Adjusts a foreground in lightness, in steps of 2 percent, until it reaches the required ratio over the background.
 * It darkens a foreground that is darker than the background and lightens any other.
 * @param foreground the foreground color that fails or passes.
 * @param background the background color.
 * @param required the ratio the adjusted foreground must reach.
 * @returns the adjusted foreground as #rrggbb, or null when a color does not parse or black and white both fall short.
 */
export function suggestAdjustedForeground(foreground: string, background: string, required: number): string | null {
	const front = parseColor(foreground);
	const back = parseColor(background);
	if (front === null || back === null) return null;
	const backdrop = opaque(back);
	const start = toHsl(opaque(over(front, backdrop)));
	const direction = luminanceOf(opaque(over(front, backdrop))) < luminanceOf(backdrop) ? -1 : 1;
	for (let step = 0; step <= SUGGESTION_STEPS; step += 1) {
		const lightness = Math.min(1, Math.max(0, start.l + direction * SUGGESTION_STEP * step));
		const candidate = roundRgb(fromHsl(start.h, start.s, lightness));
		if (ratioOf(candidate, backdrop) >= required) return hexOf(candidate);
		if (lightness === 0 || lightness === 1) break;
	}
	return null;
}

function hexOf(color: Rgba): string {
	return `#${[color.r, color.g, color.b].map((channel) => channel.toString(16).padStart(2, '0')).join('')}`;
}
