import { describe, expect, it } from 'vitest';
import { isNoFactValue, rawTextOf, factTextOf } from '#blocks/fact-list-helpers.js';
import type { FormField } from '#blocks/template-helpers.js';
import {
	firstStepWithErrorOf,
	reviewFactsOf,
	stepFieldsOf,
	stepIndexOf,
	type WizardPageStep
} from '#blocks/workflow-helpers.js';

const own = 'code-and-the-currency-s-own-decimals' as const;
const formats = { money: own, moment: 'one-form-per-table-with-the-zone-stated-once' as const };

describe('factTextOf', () => {
	it('formats money in the entry point pattern, a day by its kind, and other text as it is', () => {
		expect(factTextOf('money', { amount: '48.90', currency: 'EUR' }, formats)).toBe('EUR 48.90');
		expect(factTextOf('text', 'Taxi to the client', formats)).toBe('Taxi to the client');
	});

	it('leaves a date-looking text unchanged when its kind is text (negative)', () => {
		expect(factTextOf('text', '2026-12-20', formats)).toBe('2026-12-20');
	});

	it('draws a boolean as its text (boundary: false is a value)', () => {
		expect(factTextOf('text', false, formats)).toBe('false');
	});
});

describe('rawTextOf and isNoFactValue', () => {
	it('reads money as currency and amount, and no value as empty text', () => {
		expect(rawTextOf({ amount: '1.00', currency: 'EUR' })).toBe('EUR 1.00');
		expect(rawTextOf(null)).toBe('');
		expect(rawTextOf(undefined)).toBe('');
	});

	it('draws a dash only for no value or an empty text (negative and boundary)', () => {
		expect(isNoFactValue(null)).toBe(true);
		expect(isNoFactValue(undefined)).toBe(true);
		expect(isNoFactValue('')).toBe(true);
		expect(isNoFactValue(' ')).toBe(false);
		expect(isNoFactValue(false)).toBe(false);
		expect(isNoFactValue(true)).toBe(false);
	});
});

const fields: FormField[] = [
	{ name: 'title', kind: 'text', required: true },
	{ name: 'amount', kind: 'decimal', required: true },
	{ name: 'owner', kind: 'id', required: true, identifies: 'actor/employee' }
];

describe('stepFieldsOf', () => {
	it('returns the step fields in record order, not in the order the step lists them', () => {
		expect(stepFieldsOf(fields, ['owner', 'title']).map((field) => field.name)).toEqual(['title', 'owner']);
	});

	it('drops a name the record does not give (negative) and returns nothing for an empty step (boundary)', () => {
		expect(stepFieldsOf(fields, ['amount', 'missing']).map((field) => field.name)).toEqual(['amount']);
		expect(stepFieldsOf(fields, [])).toEqual([]);
	});
});

describe('stepIndexOf', () => {
	const steps = [{ id: 'a' }, { id: 'b' }, { id: 'c' }];

	it('finds the index of the step with the id', () => {
		expect(stepIndexOf(steps, 'b')).toBe(1);
		expect(stepIndexOf(steps, 'c')).toBe(2);
	});

	it('starts on the first step when no id is chosen or the id is unknown (boundary and negative)', () => {
		expect(stepIndexOf(steps, undefined)).toBe(0);
		expect(stepIndexOf(steps, 'zzz')).toBe(0);
	});
});

const wizardSteps: WizardPageStep[] = [
	{ id: 'details', label: 'Details', fields: ['title'] },
	{ id: 'owner', label: 'Owner', fields: ['owner', 'amount'] },
	{ id: 'review', label: 'Review', fields: [] }
];

describe('firstStepWithErrorOf', () => {
	it('returns -1 when no error is set (negative)', () => {
		expect(firstStepWithErrorOf(wizardSteps, {})).toBe(-1);
	});

	it('returns the first step that asks an errored field, including the first step (boundary)', () => {
		expect(firstStepWithErrorOf(wizardSteps, { title: 'Enter title' })).toBe(0);
		expect(firstStepWithErrorOf(wizardSteps, { amount: 'Enter amount' })).toBe(1);
	});

	it('ignores an error for a field no step asks (negative)', () => {
		expect(firstStepWithErrorOf(wizardSteps, { notAsked: 'x' })).toBe(-1);
	});
});

describe('reviewFactsOf', () => {
	const reviewFields: FormField[] = [
		{ name: 'title', kind: 'text', required: true },
		{ name: 'amount', kind: 'decimal', required: false },
		{ name: 'agreed', kind: 'boolean', required: false },
		{ name: 'priority', kind: 'choice', required: false, choices: ['low', 'high'] },
		{ name: 'owner', kind: 'id', required: true, identifies: 'actor/employee' }
	];
	const changed: string[] = [];
	const facts = reviewFactsOf({
		steps: [
			{ id: 'details', label: 'Details', fields: ['title', 'amount', 'agreed', 'priority'] },
			{ id: 'owner', label: 'Owner', fields: ['owner'] },
			{ id: 'review', label: 'Review', fields: [] }
		],
		fields: reviewFields,
		values: { title: 'Taxi', amount: '', agreed: true, priority: 'high', owner: 'EMP-101' },
		labels: { title: { label: 'Title' }, priority: { label: 'Priority', choices: { high: 'High' } } },
		options: { owner: [{ value: 'EMP-101', label: 'Ava Brandt' }] },
		review: { yes: 'Yes', no: 'No', change: (label) => `Change ${label.toLowerCase()}` },
		onChange: (stepId) => changed.push(stepId)
	});

	it('gives one fact for each field of every step before the review, in step order', () => {
		expect(facts.map((fact) => fact.name)).toEqual(['title', 'amount', 'agreed', 'priority', 'owner']);
	});

	it('draws a typed answer by its text, a reference by its option label, and an empty answer as no value', () => {
		const byName = Object.fromEntries(facts.map((fact) => [fact.name, fact]));
		expect(byName.title?.value).toBe('Taxi');
		expect(byName.title?.label).toBe('Title');
		expect(byName.owner?.value).toBe('Ava Brandt');
		expect(byName.owner?.kind).toBe('id');
		expect(byName.priority?.value).toBe('High');
		expect(byName.amount?.value).toBeNull();
		expect(byName.amount?.kind).toBe('quantity');
	});

	it('draws a checkbox answer as yes or no, and a false answer as no (boundary)', () => {
		const agreed = facts.find((fact) => fact.name === 'agreed');
		expect(agreed?.value).toBe('Yes');
		const declined = reviewFactsOf({
			steps: [{ id: 'details', label: 'Details', fields: ['agreed'] }, { id: 'review', label: 'Review', fields: [] }],
			fields: reviewFields,
			values: { agreed: false },
			labels: {},
			options: {},
			review: { yes: 'Yes', no: 'No', change: (label) => label },
			onChange: () => undefined
		});
		expect(declined[0]?.value).toBe('No');
	});

	it('gives each fact a change action that returns to the step that asks it', () => {
		facts.find((fact) => fact.name === 'title')?.onChange?.();
		facts.find((fact) => fact.name === 'owner')?.onChange?.();
		expect(changed).toEqual(['details', 'owner']);
		expect(facts.find((fact) => fact.name === 'title')?.changeLabel).toBe('Change title');
	});
});
