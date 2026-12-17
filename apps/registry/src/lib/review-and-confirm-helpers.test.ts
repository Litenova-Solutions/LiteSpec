import { describe, expect, it, vi } from 'vitest';
import {
	alertTextOf,
	changeOf,
	confirmRuns,
	sectionsWithFacts,
	type ReviewSection,
} from '#blocks/review-and-confirm-helpers.js';
import type { FactListItem } from '#blocks/fact-list-helpers.js';

const amount: FactListItem = { name: 'amount', kind: 'money', label: 'Amount', value: { amount: '48.90', currency: 'EUR' } };
const named = (label: string) => `Change ${label}`;

describe('sectionsWithFacts', () => {
	it('returns an empty list when there are no sections', () => {
		expect(sectionsWithFacts([])).toEqual([]);
	});

	it('drops a section with no facts and keeps the order of the rest', () => {
		const sections: ReviewSection[] = [
			{ id: 'expense', title: 'Expense', facts: [amount] },
			{ id: 'notes', title: 'Notes', facts: [] },
			{ id: 'payment', facts: [amount] },
		];
		expect(sectionsWithFacts(sections).map((section) => section.id)).toEqual(['expense', 'payment']);
	});

	it('keeps a section that holds exactly one fact', () => {
		const sections: ReviewSection[] = [{ id: 'one', facts: [amount] }];
		expect(sectionsWithFacts(sections)).toHaveLength(1);
	});
});

describe('changeOf', () => {
	it('draws an anchor with the accessible name built from the answer label', () => {
		const fact: FactListItem = { ...amount, changeHref: '#amount' };
		expect(changeOf(fact, named)).toEqual({ changeHref: '#amount', changeLabel: 'Change Amount', onChange: undefined });
	});

	it('draws a button whose press runs the fact own action and the review handler with the fact name', () => {
		const own = vi.fn();
		const handler = vi.fn();
		const fact: FactListItem = { ...amount, onChange: own };
		const change = changeOf(fact, named, handler);
		expect(change.changeHref).toBeUndefined();
		expect(change.changeLabel).toBe('Change Amount');
		change.onChange?.();
		expect(own).toHaveBeenCalledTimes(1);
		expect(handler).toHaveBeenCalledWith('amount');
	});

	it('runs no handler when the review gave none', () => {
		const own = vi.fn();
		const change = changeOf({ ...amount, onChange: own }, named);
		expect(() => change.onChange?.()).not.toThrow();
		expect(own).toHaveBeenCalledTimes(1);
	});

	it('gives an answer with no change target no link and no name', () => {
		expect(changeOf(amount, named, vi.fn())).toEqual({
			changeHref: undefined,
			changeLabel: undefined,
			onChange: undefined,
		});
	});

	it('prefers the anchor when an answer names both an address and an action', () => {
		const change = changeOf({ ...amount, changeHref: '#amount', onChange: vi.fn() }, named, vi.fn());
		expect(change.changeHref).toBe('#amount');
		expect(change.onChange).toBeUndefined();
	});
});

describe('confirmRuns', () => {
	it('runs a press of a ready review that holds no press', () => {
		expect(confirmRuns('ready', false)).toBe(true);
	});

	it('runs no press while the review is pending', () => {
		expect(confirmRuns('pending', false)).toBe(false);
	});

	it('runs no second press while a press is held', () => {
		expect(confirmRuns('ready', true)).toBe(false);
	});

	it('runs a press again after a refusal or a failed check, once the hold is released', () => {
		expect(confirmRuns('refused', false)).toBe(true);
		expect(confirmRuns('error', false)).toBe(true);
	});
});

describe('alertTextOf', () => {
	it('draws the failed-check sentence for the error state, whatever the refusal', () => {
		expect(alertTextOf('error', 'Refused', 'Could not check')).toBe('Could not check');
	});

	it('draws the refusal sentence for the refused state', () => {
		expect(alertTextOf('refused', 'Attach a receipt', 'Could not check')).toBe('Attach a receipt');
	});

	it('draws no alert for the refused state with no refusal', () => {
		expect(alertTextOf('refused', undefined, 'Could not check')).toBeUndefined();
	});

	it('draws no alert for the ready and pending states', () => {
		expect(alertTextOf('ready', 'Attach a receipt', 'Could not check')).toBeUndefined();
		expect(alertTextOf('pending', 'Attach a receipt', 'Could not check')).toBeUndefined();
	});
});
