/** The clear button shows only when a value is set and the field can change it. */
export function canClearValue(
	clearable: boolean,
	disabled: boolean,
	loading: boolean,
	value: string
): boolean {
	return clearable && !disabled && !loading && value !== '';
}

/** An error message is present only when it is a non-empty string. */
export function hasErrorMessage(error: string | null | undefined): error is string {
	return error != null && error !== '';
}

export interface ToggleSelectionResult {
	values: string[];
	/** True when a new value was refused because the selection is at its limit. */
	refused: boolean;
}

/**
 * Adds or removes one value. A selected value is always removed, even at the
 * limit. A new value is refused when the selection already holds maxSelected
 * values; without a limit every new value is added.
 */
export function toggleSelection(
	values: readonly string[],
	value: string,
	maxSelected?: number
): ToggleSelectionResult {
	if (values.includes(value)) {
		return { values: values.filter((entry) => entry !== value), refused: false };
	}
	if (maxSelected !== undefined && values.length >= maxSelected) {
		return { values: [...values], refused: true };
	}
	return { values: [...values, value], refused: false };
}

/**
 * The last selected value that Backspace in an empty search removes. Locked
 * values, such as disabled options, are skipped. Returns undefined when no
 * value may be removed.
 */
export function lastRemovableValue(
	values: readonly string[],
	isLocked: (value: string) => boolean
): string | undefined {
	return [...values].reverse().find((value) => !isLocked(value));
}
