import { describe, expect, it } from 'vitest';
import {
	canClearValue,
	hasErrorMessage,
	lastRemovableValue,
	toggleSelection
} from '#blocks/combobox-helpers.js';

// Expected values come from the rules the specification states: a single-select
// combobox clears only a chosen value on an enabled, idle field; an error is
// shown only when it is a message; a multi-select refuses a new value at its
// limit, removes a selected value at any time, and Backspace in an empty search
// removes the last chip that has a remove control.

describe('canClearValue', () => {
	it('offers the clear control for a chosen value on a clearable, enabled, idle field', () => {
		expect(canClearValue(true, false, false, 'travel')).toBe(true);
	});

	it('offers no clear control when the field is not clearable', () => {
		expect(canClearValue(false, false, false, 'travel')).toBe(false);
	});

	it('offers no clear control on a disabled or loading field', () => {
		expect(canClearValue(true, true, false, 'travel')).toBe(false);
		expect(canClearValue(true, false, true, 'travel')).toBe(false);
	});

	it('offers no clear control when no value is chosen', () => {
		expect(canClearValue(true, false, false, '')).toBe(false);
	});
});

describe('hasErrorMessage', () => {
	it('reports a non-empty message as an error to show', () => {
		expect(hasErrorMessage('Choose an expense category.')).toBe(true);
	});

	it('reports no error for null or undefined', () => {
		expect(hasErrorMessage(null)).toBe(false);
		expect(hasErrorMessage(undefined)).toBe(false);
	});

	it('reports no error for an empty string, the boundary of a message', () => {
		expect(hasErrorMessage('')).toBe(false);
	});

	it('reports a single space as a message, because it is not empty', () => {
		expect(hasErrorMessage(' ')).toBe(true);
	});
});

describe('toggleSelection', () => {
	it('adds a new value when no limit is set', () => {
		expect(toggleSelection(['travel'], 'meals')).toEqual({
			values: ['travel', 'meals'],
			refused: false
		});
	});

	it('removes a selected value', () => {
		expect(toggleSelection(['travel', 'meals'], 'travel')).toEqual({
			values: ['meals'],
			refused: false
		});
	});

	it('refuses a new value when the selection is already at its limit', () => {
		expect(toggleSelection(['travel', 'lodging'], 'meals', 2)).toEqual({
			values: ['travel', 'lodging'],
			refused: true
		});
	});

	it('adds a new value when the selection is one below its limit', () => {
		expect(toggleSelection(['travel'], 'meals', 2)).toEqual({
			values: ['travel', 'meals'],
			refused: false
		});
	});

	it('removes a selected value even when the selection is at its limit', () => {
		expect(toggleSelection(['travel', 'lodging'], 'lodging', 2)).toEqual({
			values: ['travel'],
			refused: false
		});
	});

	it('refuses every new value when the limit is zero', () => {
		expect(toggleSelection([], 'travel', 0)).toEqual({ values: [], refused: true });
	});

	it('leaves the input array unchanged', () => {
		const input = ['travel'];
		toggleSelection(input, 'meals');
		expect(input).toEqual(['travel']);
	});
});

describe('lastRemovableValue', () => {
	it('returns the last selected value when none is locked', () => {
		expect(lastRemovableValue(['travel', 'lodging'], () => false)).toBe('lodging');
	});

	it('returns undefined when every selected value is locked', () => {
		expect(lastRemovableValue(['travel', 'lodging'], () => true)).toBeUndefined();
	});

	it('returns undefined for an empty selection, the boundary of the list', () => {
		expect(lastRemovableValue([], () => false)).toBeUndefined();
	});

	it('skips a locked last value and returns the one before it', () => {
		const locked = new Set(['meals']);
		expect(lastRemovableValue(['travel', 'meals'], (value) => locked.has(value))).toBe('travel');
	});
});
