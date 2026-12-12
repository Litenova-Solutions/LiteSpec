import { describe, expect, it } from 'vitest';
import {
	confirmNameMatches,
	detailDrawerSizeClass,
	isBrowserReservedShortcut,
	isCompanionBusy,
	isPaletteToggle,
	outsideClickDismisses,
	type DetailDrawerSize
} from '#blocks/overlay-helpers.js';

// Expected values come from the specification: a destructive confirm closes only
// through Cancel or Escape; a typed name matches exactly after trimming surrounding
// spaces; the browser keys in the reserved list are the defaults that browsers own.

function keyEvent(
	key: string,
	modifiers: Partial<Pick<KeyboardEvent, 'ctrlKey' | 'metaKey' | 'shiftKey' | 'altKey'>> = {}
): Pick<KeyboardEvent, 'key' | 'ctrlKey' | 'metaKey' | 'shiftKey' | 'altKey'> {
	return {
		key,
		ctrlKey: modifiers.ctrlKey ?? false,
		metaKey: modifiers.metaKey ?? false,
		shiftKey: modifiers.shiftKey ?? false,
		altKey: modifiers.altKey ?? false
	};
}

describe('confirmNameMatches', () => {
	it('accepts the exact name', () => {
		expect(confirmNameMatches('Registry workspace', 'Registry workspace')).toBe(true);
	});

	it('ignores spaces around the typed name', () => {
		expect(confirmNameMatches('Registry workspace', '  Registry workspace  ')).toBe(true);
	});

	it('rejects a name with different letter case', () => {
		expect(confirmNameMatches('Registry workspace', 'registry workspace')).toBe(false);
	});

	it('rejects a name one character short', () => {
		expect(confirmNameMatches('Registry workspace', 'Registry workspac')).toBe(false);
	});

	it('needs no typing when the name is unset or blank', () => {
		expect(confirmNameMatches(undefined, '')).toBe(true);
		expect(confirmNameMatches('   ', '')).toBe(true);
	});
});

describe('outsideClickDismisses', () => {
	it('closes a default confirm on an outside click', () => {
		expect(outsideClickDismisses('default', false)).toBe(true);
	});

	it('keeps a destructive confirm open on an outside click', () => {
		expect(outsideClickDismisses('destructive', false)).toBe(false);
	});

	it('keeps a running confirm open on an outside click', () => {
		expect(outsideClickDismisses('default', true)).toBe(false);
	});

	it('keeps a running destructive confirm open on an outside click', () => {
		expect(outsideClickDismisses('destructive', true)).toBe(false);
	});
});

describe('isCompanionBusy', () => {
	it('is idle when nothing is in flight', () => {
		expect(isCompanionBusy(false, false, false)).toBe(false);
	});

	it('is busy when the parent reports a pending question', () => {
		expect(isCompanionBusy(true, false, false)).toBe(true);
	});

	it('is busy while this panel sends a question', () => {
		expect(isCompanionBusy(false, true, false)).toBe(true);
	});

	it('is busy while an assistant answer is pending or streaming', () => {
		expect(isCompanionBusy(false, false, true)).toBe(true);
	});

	it('stays busy when every source is active', () => {
		expect(isCompanionBusy(true, true, true)).toBe(true);
	});
});

describe('isPaletteToggle', () => {
	it('opens or closes on Ctrl+K', () => {
		expect(isPaletteToggle(keyEvent('k', { ctrlKey: true }))).toBe(true);
	});

	it('opens or closes on Cmd+K', () => {
		expect(isPaletteToggle(keyEvent('k', { metaKey: true }))).toBe(true);
	});

	it('accepts uppercase K with Ctrl, as with Caps Lock on', () => {
		expect(isPaletteToggle(keyEvent('K', { ctrlKey: true }))).toBe(true);
	});

	it('ignores plain K without a command modifier', () => {
		expect(isPaletteToggle(keyEvent('k'))).toBe(false);
	});

	it('ignores Ctrl+Shift+K', () => {
		expect(isPaletteToggle(keyEvent('k', { ctrlKey: true, shiftKey: true }))).toBe(false);
	});

	it('ignores Ctrl+Alt+K', () => {
		expect(isPaletteToggle(keyEvent('k', { ctrlKey: true, altKey: true }))).toBe(false);
	});

	it('ignores Ctrl+J, a different key', () => {
		expect(isPaletteToggle(keyEvent('j', { ctrlKey: true }))).toBe(false);
	});
});

describe('isBrowserReservedShortcut', () => {
	it('reserves the browser defaults for a command letter', () => {
		expect(isBrowserReservedShortcut(['mod', 't'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'w'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'n'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'r'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'f'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'l'])).toBe(true);
	});

	it('reserves the palette key itself', () => {
		expect(isBrowserReservedShortcut(['mod', 'k'])).toBe(true);
	});

	it('reserves the browser defaults for Shift with a command letter', () => {
		expect(isBrowserReservedShortcut(['mod', 'shift', 'i'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'shift', 't'])).toBe(true);
		expect(isBrowserReservedShortcut(['mod', 'shift', 'n'])).toBe(true);
	});

	it('reserves function keys', () => {
		expect(isBrowserReservedShortcut(['f5'])).toBe(true);
	});

	it('reserves a bare letter, which would fire while the user types', () => {
		expect(isBrowserReservedShortcut(['n'])).toBe(true);
	});

	it('reserves an Alt chord, which opens browser menus on Windows', () => {
		expect(isBrowserReservedShortcut(['alt', 'f'])).toBe(true);
	});

	it('reserves an empty list and a modifier with no key', () => {
		expect(isBrowserReservedShortcut([])).toBe(true);
		expect(isBrowserReservedShortcut(['mod'])).toBe(true);
	});

	it('leaves a command with punctuation free', () => {
		expect(isBrowserReservedShortcut(['mod', '.'])).toBe(false);
		expect(isBrowserReservedShortcut(['mod', ','])).toBe(false);
	});

	it('reads tokens regardless of case and surrounding spaces', () => {
		expect(isBrowserReservedShortcut([' Mod ', 'T '])).toBe(true);
		expect(isBrowserReservedShortcut(['MOD', '.'])).toBe(false);
	});
});

describe('detailDrawerSizeClass', () => {
	const sizes: DetailDrawerSize[] = ['sm', 'md', 'lg'];

	it('scopes every size to the right-side sheet, so it outranks the stock width', () => {
		for (const size of sizes) {
			expect(detailDrawerSizeClass(size).startsWith('data-[side=right]:')).toBe(true);
		}
	});

	it('does not emit an unscoped width class, which the stock selector would override', () => {
		for (const size of sizes) {
			expect(detailDrawerSizeClass(size).startsWith('sm:')).toBe(false);
		}
	});

	it('gives each size its own width', () => {
		const classes = sizes.map((size) => detailDrawerSizeClass(size));
		expect(new Set(classes).size).toBe(sizes.length);
	});
});
