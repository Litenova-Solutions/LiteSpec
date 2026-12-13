import { describe, expect, it } from 'vitest';
import {
	choiceControlOf,
	controlOf,
	draftChanged,
	fieldAnchorOf,
	filterControlOf,
	formErrorItemsOf,
	forcedStateOf,
	isEmptyValue,
	isTemplateState,
	isWellFormed,
	listColumnPriorityOf,
	validationErrorsOf,
	type FormField
} from '#blocks/template-helpers.js';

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

describe('controlOf', () => {
	it('draws the control Appendix C names for each record type', () => {
		const field = (kind: FormField['kind']): FormField => ({ name: 'f', kind, required: false });
		expect(controlOf(field('text'))).toBe('input');
		expect(controlOf(field('email'))).toBe('email');
		expect(controlOf(field('integer'))).toBe('numeric');
		expect(controlOf(field('decimal'))).toBe('numeric');
		expect(controlOf(field('money'))).toBe('money');
		expect(controlOf(field('boolean'))).toBe('checkbox');
		expect(controlOf(field('date'))).toBe('date-input');
		expect(controlOf(field('date-time'))).toBe('date-time');
		expect(controlOf(field('duration'))).toBe('duration');
		expect(controlOf(field('file'))).toBe('file-upload');
		expect(controlOf(field('object'))).toBe('field-group');
		expect(controlOf(field('list'))).toBe('line-items');
	});

	it('draws a reference combobox for an id that names an aggregate, and a plain input for one that names none', () => {
		expect(controlOf({ name: 'owner', kind: 'id', required: false, identifies: 'actor/employee' })).toBe('reference-combobox');
		expect(controlOf({ name: 'owner', kind: 'id', required: false })).toBe('input');
	});

	it('refuses a kind the record does not state at compile time', () => {
		// @ts-expect-error a kind outside the record types does not type-check
		const unknown = controlOf({ name: 'f', kind: 'colour', required: false });
		expect(unknown).toBeUndefined();
	});
});

describe('choiceControlOf', () => {
	it('draws a radio group for one value up to five options, a select from six to fifteen, a combobox above', () => {
		expect(choiceControlOf(1, false)).toBe('radio-group');
		expect(choiceControlOf(5, false)).toBe('radio-group');
		expect(choiceControlOf(6, false)).toBe('select');
		expect(choiceControlOf(15, false)).toBe('select');
		expect(choiceControlOf(16, false)).toBe('combobox');
	});

	it('draws a checkbox group for several values up to seven options, a multi-select combobox above', () => {
		expect(choiceControlOf(2, true)).toBe('checkbox-group');
		expect(choiceControlOf(7, true)).toBe('checkbox-group');
		expect(choiceControlOf(8, true)).toBe('multi-select-combobox');
	});

	it('draws a plain input for a choice with no options, not a control with nothing to pick', () => {
		expect(choiceControlOf(0, false)).toBe('input');
		expect(choiceControlOf(0, true)).toBe('input');
		expect(controlOf({ name: 'f', kind: 'choice', required: false })).toBe('input');
	});
});

describe('isEmptyValue', () => {
	it('reads no value, blank text, an empty list and money missing a part as empty', () => {
		expect(isEmptyValue(undefined)).toBe(true);
		expect(isEmptyValue(null)).toBe(true);
		expect(isEmptyValue('   ')).toBe(true);
		expect(isEmptyValue([])).toBe(true);
		expect(isEmptyValue({ amount: '12.50', currency: '' })).toBe(true);
	});

	it('reads false, a filled text and a filled list as a value', () => {
		expect(isEmptyValue(false)).toBe(false);
		expect(isEmptyValue('a')).toBe(false);
		expect(isEmptyValue(['email'])).toBe(false);
	});
});

describe('isWellFormed', () => {
	const kind = (value: FormField['kind']): FormField => ({ name: 'f', kind: value, required: false });

	it('accepts a whole number for integer and a decimal for decimal, and refuses text and fractions for integer', () => {
		expect(isWellFormed(kind('integer'), '12')).toBe(true);
		expect(isWellFormed(kind('integer'), '1.5')).toBe(false);
		expect(isWellFormed(kind('decimal'), '1.50')).toBe(true);
		expect(isWellFormed(kind('decimal'), 'abc')).toBe(false);
	});

	it('accepts an address for email and refuses text without an at sign', () => {
		expect(isWellFormed(kind('email'), 'name@example.com')).toBe(true);
		expect(isWellFormed(kind('email'), 'name.example.com')).toBe(false);
	});

	it('accepts money at the currency decimals, and refuses more decimals than the currency carries or a lower-case code', () => {
		expect(isWellFormed(kind('money'), { amount: '12.50', currency: 'USD' })).toBe(true);
		expect(isWellFormed(kind('money'), { amount: '1200', currency: 'JPY' })).toBe(true);
		expect(isWellFormed(kind('money'), { amount: '1200.5', currency: 'JPY' })).toBe(false);
		expect(isWellFormed(kind('money'), { amount: '12.505', currency: 'USD' })).toBe(false);
		expect(isWellFormed(kind('money'), { amount: '1.125', currency: 'KWD' })).toBe(true);
		expect(isWellFormed(kind('money'), { amount: '12.50', currency: 'usd' })).toBe(false);
	});

	it('does not check an empty value, which the required rule checks', () => {
		expect(isWellFormed(kind('integer'), '')).toBe(true);
	});
});

describe('validationErrorsOf', () => {
	const messages = {
		required: (label: string) => `${label} is required`,
		invalid: (label: string) => `${label} is not valid`
	};
	const labelOf = (name: string) => name.toUpperCase();

	it('names each required field that is empty, and a required checkbox that is not ticked', () => {
		const fields: FormField[] = [
			{ name: 'title', kind: 'text', required: true },
			{ name: 'agreed', kind: 'boolean', required: true }
		];
		expect(validationErrorsOf(fields, { title: '', agreed: false }, labelOf, messages)).toEqual({
			title: 'TITLE is required',
			agreed: 'AGREED is required'
		});
	});

	it('passes a required field that holds a value, and an optional field that is empty', () => {
		const fields: FormField[] = [
			{ name: 'title', kind: 'text', required: true },
			{ name: 'note', kind: 'text', required: false }
		];
		expect(validationErrorsOf(fields, { title: 'Train fare', note: '' }, labelOf, messages)).toEqual({});
	});

	it('names a filled field whose value has the wrong shape, and skips object and list fields', () => {
		const fields: FormField[] = [
			{ name: 'amount', kind: 'decimal', required: true },
			{ name: 'address', kind: 'object', required: true, fields: [] },
			{ name: 'lines', kind: 'list', required: true }
		];
		expect(validationErrorsOf(fields, { amount: 'ten', address: '', lines: '' }, labelOf, messages)).toEqual({
			amount: 'AMOUNT is not valid'
		});
	});
});

describe('formErrorItemsOf', () => {
	const fields: FormField[] = [
		{ name: 'title', kind: 'text', required: true },
		{ name: 'amount', kind: 'decimal', required: true },
		{ name: 'receipt', kind: 'id', required: false, identifies: 'aggregate/spending.receipt' }
	];

	it('lists each message once in record order', () => {
		expect(formErrorItemsOf(fields, { amount: 'bad', title: 'required' })).toEqual([
			{ field: 'title', text: 'required' },
			{ field: 'amount', text: 'bad' }
		]);
	});

	it('replaces the field message with the refusal that governs the field, and keeps one entry for it', () => {
		const items = formErrorItemsOf(fields, { receipt: 'missing' }, { field: 'receipt', text: 'Attach the receipt.' });
		expect(items).toEqual([{ field: 'receipt', text: 'Attach the receipt.' }]);
	});

	it('lists a refusal that names no field last, with no field', () => {
		const items = formErrorItemsOf(fields, { title: 'required' }, { text: 'Try again later.' });
		expect(items).toEqual([
			{ field: 'title', text: 'required' },
			{ field: null, text: 'Try again later.' }
		]);
	});

	it('keeps a message for a name no field has, with no field', () => {
		expect(formErrorItemsOf(fields, { other: 'unknown' })).toEqual([{ field: null, text: 'unknown' }]);
	});

	it('lists nothing when there are no messages', () => {
		expect(formErrorItemsOf(fields, {})).toEqual([]);
	});
});

describe('draftChanged', () => {
	it('reads an identical draft as unchanged, and a changed text, list order or money as changed', () => {
		expect(draftChanged({ title: 'a', tags: ['x', 'y'] }, { title: 'a', tags: ['x', 'y'] })).toBe(false);
		expect(draftChanged({ title: 'a' }, { title: 'b' })).toBe(true);
		expect(draftChanged({ tags: ['x', 'y'] }, { tags: ['y', 'x'] })).toBe(true);
		expect(draftChanged({ price: null }, { price: { amount: '1.00', currency: 'EUR' } })).toBe(true);
		expect(draftChanged({ price: { amount: '1.00', currency: 'EUR' } }, { price: { amount: '1.00', currency: 'EUR' } })).toBe(false);
	});

	it('reads a value entered in a field that started empty as a change', () => {
		expect(draftChanged({ title: '' }, { title: 'Taxi' })).toBe(true);
	});
});

describe('fieldAnchorOf', () => {
	it('gives the control of a field a stable id the error summary links to', () => {
		expect(fieldAnchorOf('amount')).toBe('field-amount');
		expect(fieldAnchorOf('address.city')).toBe('field-address.city');
	});
});
