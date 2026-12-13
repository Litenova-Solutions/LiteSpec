import { describe, expect, it } from 'vitest';
import { filterControlOf, forcedStateOf, isTemplateState, listColumnPriorityOf } from '#blocks/template-helpers.js';

describe('forcedStateOf', () => {
	const allowed = ['ready', 'loading', 'error'] as const;

	it('reads a state the template can draw from the address', () => {
		expect(forcedStateOf('?litespec-state=error', allowed)).toBe('error');
		expect(forcedStateOf('?litespec-state=ready', allowed)).toBe('ready');
	});

	it('reads nothing when the state is not allowed, not a token, or absent', () => {
		expect(forcedStateOf('?litespec-state=refused', allowed)).toBeNull();
		expect(forcedStateOf('?litespec-state=bogus', allowed)).toBeNull();
		expect(forcedStateOf('?other=error', allowed)).toBeNull();
		expect(forcedStateOf('', allowed)).toBeNull();
	});
});

describe('isTemplateState', () => {
	it('accepts the ten tokens and refuses everything else', () => {
		expect(isTemplateState('first-use')).toBe(true);
		expect(isTemplateState('no-results')).toBe(true);
		expect(isTemplateState('Loading')).toBe(false);
		expect(isTemplateState(null)).toBe(false);
	});
});

describe('filterControlOf', () => {
	it('draws no control for no choices, tabs up to five, a facet above five', () => {
		expect(filterControlOf(0)).toBe('none');
		expect(filterControlOf(1)).toBe('tabs');
		expect(filterControlOf(5)).toBe('tabs');
		expect(filterControlOf(6)).toBe('facet');
	});
});

describe('listColumnPriorityOf', () => {
	it('keeps the row name, money and status at primary', () => {
		expect(listColumnPriorityOf('text', true)).toBe('primary');
		expect(listColumnPriorityOf('money', false)).toBe('primary');
		expect(listColumnPriorityOf('status', false)).toBe('primary');
	});

	it('hides other text, quantity and dates first, and ids before all', () => {
		expect(listColumnPriorityOf('text', false)).toBe('secondary');
		expect(listColumnPriorityOf('quantity', false)).toBe('secondary');
		expect(listColumnPriorityOf('date', false)).toBe('secondary');
		expect(listColumnPriorityOf('date-time', false)).toBe('secondary');
		expect(listColumnPriorityOf('id', false)).toBe('optional');
		expect(listColumnPriorityOf('id', true)).toBe('optional');
	});
});
