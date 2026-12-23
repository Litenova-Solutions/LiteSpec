/**
 * Pure rules for the overlay items: the confirm dialog, the companion sheet, the
 * command palette and the detail drawer. The items import these, and the tests
 * prove them without a component.
 */

const modifierKeys = new Set(['mod', 'ctrl', 'cmd', 'meta', 'alt', 'shift']);
const commandKeys = new Set(['mod', 'ctrl', 'cmd', 'meta']);
// Letters that a browser takes for its own commands when Shift is held with Mod.
const shiftReservedLetters = new Set([
	'b',
	'c',
	'e',
	'f',
	'g',
	'h',
	'i',
	'j',
	'm',
	'n',
	'o',
	'p',
	'r',
	't',
	'w'
]);

/**
 * Whether the typed text satisfies the name the user must enter. An unset or
 * blank name needs no typing. Surrounding spaces are ignored; case is not.
 */
export function confirmNameMatches(expected: string | undefined, typed: string): boolean {
	if (expected === undefined || expected.trim() === '') {
		return true;
	}
	return typed.trim() === expected.trim();
}

/**
 * Whether an outside click may dismiss the dialog. A destructive confirm stays
 * open for an outside click, so it closes only through Cancel or Escape. A
 * confirm that is running stays open for every dismissal.
 */
export function outsideClickDismisses(variant: 'default' | 'destructive', pending: boolean): boolean {
	return variant !== 'destructive' && !pending;
}

/**
 * Whether the companion panel counts a question as in flight. It is busy while the
 * parent reports a pending question, while a question is being sent from the panel,
 * or while an assistant answer is still pending or streaming.
 */
export function isCompanionBusy(
	pending: boolean,
	inFlight: boolean,
	hasActiveStatus: boolean
): boolean {
	return pending || inFlight || hasActiveStatus;
}

/**
 * Whether the palette opens or closes on this key press: Mod+K, with no Shift and
 * no Alt. The palette owns this binding, so an item must not claim it.
 */
export function isPaletteToggle(
	event: Pick<KeyboardEvent, 'key' | 'ctrlKey' | 'metaKey' | 'shiftKey' | 'altKey'>
): boolean {
	return (
		event.key.toLowerCase() === 'k' &&
		(event.ctrlKey || event.metaKey) &&
		!event.shiftKey &&
		!event.altKey
	);
}

/**
 * Whether a shortcut collides with a key a browser or the palette already owns.
 * Mod with a letter or digit, Alt with anything, a bare key and a function key are
 * reserved. Mod with Shift and one of the letters in `shiftReservedLetters` is
 * reserved. A shortcut needs exactly one key besides its modifiers.
 */
export function isBrowserReservedShortcut(tokens: readonly string[]): boolean {
	const normalized = tokens
		.map((token) => token.trim().toLowerCase())
		.filter((token) => token !== '');
	const keys = normalized.filter((token) => !modifierKeys.has(token));
	const [key] = keys;
	if (keys.length !== 1 || key === undefined) {
		return true;
	}
	if (/^f\d{1,2}$/.test(key)) {
		return true;
	}
	const hasCommand = normalized.some((token) => commandKeys.has(token));
	const hasShift = normalized.includes('shift');
	const hasAlt = normalized.includes('alt');
	if (!hasCommand || hasAlt) {
		return true;
	}
	if (!hasShift) {
		return /^[a-z0-9]$/.test(key) || key === '+' || key === '-' || key === '=';
	}
	return /^[a-z]$/.test(key) && shiftReservedLetters.has(key);
}

export type DetailDrawerSize = 'sm' | 'md' | 'lg';

// The stock sheet sets its width on `data-[side=right]`, which outranks a plain
// class, so the size classes carry the same variant to win the cascade.
const detailDrawerSizeClasses: Record<DetailDrawerSize, string> = {
	sm: 'data-[side=right]:sm:max-w-sm',
	md: 'data-[side=right]:sm:max-w-md',
	lg: 'data-[side=right]:sm:max-w-xl'
};

/** The class that sets the drawer's width at the sm breakpoint and above. */
export function detailDrawerSizeClass(size: DetailDrawerSize): string {
	return detailDrawerSizeClasses[size];
}
