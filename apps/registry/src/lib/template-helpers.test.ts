import { describe, expect, it } from 'vitest';
import {
	choiceControlOf,
	controlOf,
	draftChanged,
	drawnFieldsOf,
	fieldAnchorOf,
	filterControlOf,
	fileValueOf,
	formErrorItemsOf,
	forcedStateOf,
	isEmptyValue,
	isInstantText,
	isLinesValue,
	isMoneyExact,
	isTemplateState,
	isWellFormed,
	lineCellKeyOf,
	lineCellOf,
	lineColumnsOf,
	lineErrorsOf,
	lineValidationsOf,
	linesValueOf,
	listColumnPriorityOf,
	listValueOf,
	messagesByFieldOf,
	payloadOf,
	recordStateTokens,
	routeBoundNamesOf,
	templateStates,
	uploadRulesOf,
	summaryTargetOf,
	validationErrorsOf,
	type FormContractEntry,
	type FormField,
	type ReportContractEntry,
	type ScreenFormField,
	type WorkbenchModeEntry
} from '#blocks/template-helpers.js';
import { lineIdKey } from '#blocks/line-items-helpers.js';
import type { UploadedFile } from '#blocks/file-upload-helpers.js';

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

	it('never forces a guard state from the address, even when the template can draw one', () => {
		// signedOut and noBusiness come from session and tenancy, so the sweep
		// must not reach them through litespec-state.
		expect(forcedStateOf('?litespec-state=signedOut', [...templateStates])).toBeNull();
		expect(forcedStateOf('?litespec-state=noBusiness', [...templateStates])).toBeNull();
		expect(forcedStateOf('?litespec-state=loading', [...templateStates])).toBe('loading');
		expect(forcedStateOf('?litespec-state=ready', [...templateStates])).toBe('ready');
	});
});

describe('recordStateTokens', () => {
	it('names exactly the nine display tokens a screen record names, in order', () => {
		expect([...recordStateTokens]).toEqual([
			'loading',
			'empty',
			'first-use',
			'no-results',
			'not-found',
			'forbidden',
			'error',
			'submitting',
			'refused'
		]);
		expect(recordStateTokens).toHaveLength(9);
	});

	it('keeps the guard states and ready out of the record tokens', () => {
		expect(recordStateTokens).not.toContain('signedOut');
		expect(recordStateTokens).not.toContain('noBusiness');
		expect(recordStateTokens).not.toContain('ready');
	});

	it('draws ready and the two guard states beside the nine record tokens', () => {
		expect([...templateStates]).toEqual(['ready', ...recordStateTokens, 'signedOut', 'noBusiness']);
		expect(templateStates).toHaveLength(12);
		for (const token of recordStateTokens) {
			expect(isTemplateState(token)).toBe(true);
		}
		expect(isTemplateState('signedOut')).toBe(true);
		expect(isTemplateState('noBusiness')).toBe(true);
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

	it('keeps the identity column primary whatever its kind, id and quantity included', () => {
		expect(listColumnPriorityOf('id', false, true)).toBe('primary');
		expect(listColumnPriorityOf('id', true, true)).toBe('primary');
		expect(listColumnPriorityOf('quantity', false, true)).toBe('primary');
		for (const kind of ['money', 'date', 'date-time', 'status', 'text'] as const) {
			expect(listColumnPriorityOf(kind, false, true)).toBe('primary');
		}
	});

	it('reads an explicit false identity exactly as the two-argument call', () => {
		expect(listColumnPriorityOf('id', false, false)).toBe('optional');
		expect(listColumnPriorityOf('quantity', false, false)).toBe('secondary');
		expect(listColumnPriorityOf('text', true, false)).toBe('primary');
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

	it('accepts a declared choice for a single-value field and refuses any other text', () => {
		const field: FormField = { name: 'category', kind: 'choice', required: true, choices: ['travel', 'meals'] };
		expect(isWellFormed(field, 'travel')).toBe(true);
		expect(isWellFormed(field, 'meals')).toBe(true);
		expect(isWellFormed(field, 'lodging')).toBe(false);
		expect(isWellFormed(field, 'Travel')).toBe(false);
		expect(isWellFormed(field, ['travel'])).toBe(false);
	});

	it('accepts every declared choice for a multiple field and refuses a list with an undeclared value', () => {
		const field: FormField = { name: 'tags', kind: 'choice', required: false, multiple: true, choices: ['email', 'post'] };
		expect(isWellFormed(field, ['email', 'post'])).toBe(true);
		expect(isWellFormed(field, ['post'])).toBe(true);
		expect(isWellFormed(field, 'email')).toBe(true);
		expect(isWellFormed(field, ['email', 'phone'])).toBe(false);
		expect(isWellFormed(field, [''])).toBe(false);
		expect(isWellFormed(field, 'phone')).toBe(false);
	});

	it('refuses every filled value when the field declares no choices', () => {
		const empty: FormField = { name: 'category', kind: 'choice', required: false, choices: [] };
		const unstated: FormField = { name: 'category', kind: 'choice', required: false };
		const many: FormField = { name: 'tags', kind: 'choice', required: false, multiple: true, choices: [] };
		expect(isWellFormed(empty, 'travel')).toBe(false);
		expect(isWellFormed(unstated, 'travel')).toBe(false);
		expect(isWellFormed(many, ['travel'])).toBe(false);
	});

	it('does not check an empty choice value, which the required rule checks', () => {
		const single: FormField = { name: 'category', kind: 'choice', required: true, choices: ['travel'] };
		const many: FormField = { name: 'tags', kind: 'choice', required: true, multiple: true, choices: ['email'] };
		expect(isWellFormed(single, '')).toBe(true);
		expect(isWellFormed(single, undefined)).toBe(true);
		expect(isWellFormed(many, [])).toBe(true);
		expect(isWellFormed(many, undefined)).toBe(true);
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

describe('route-bound fields', () => {
	const messages = {
		required: (label: string) => `${label} is required`,
		invalid: (label: string) => `${label} is not valid`
	};
	const labelOf = (name: string) => name.toUpperCase();
	const expense: FormField = { name: 'expense', kind: 'id', required: true, identifies: 'aggregate/spending.expense', fromRoute: 'expenseId' };

	it('splits the fields a form draws from the route-bound ones, in record order', () => {
		const fields: FormField[] = [expense, { name: 'reason', kind: 'text', required: true }];
		expect(drawnFieldsOf(fields)).toEqual([fields[1]]);
		expect(routeBoundNamesOf(fields)).toEqual(['expense']);
	});

	it('skips a required route-bound field that is empty, and still requires a field the caller sets', () => {
		const fields: FormField[] = [expense, { name: 'reason', kind: 'text', required: true }];
		expect(validationErrorsOf(fields, { expense: '', reason: '' }, labelOf, messages)).toEqual({
			reason: 'REASON is required'
		});
	});

	it('takes a route-bound field out of the unsaved-changes comparison, and keeps every other field in it', () => {
		expect(draftChanged({ expense: 'EXP-1', reason: '' }, { expense: 'EXP-2', reason: '' }, ['expense'])).toBe(false);
		expect(draftChanged({ expense: 'EXP-1', reason: '' }, { expense: 'EXP-2', reason: 'Late' }, ['expense'])).toBe(true);
		expect(draftChanged({ expense: 'EXP-1', reason: '' }, { expense: 'EXP-2', reason: '' })).toBe(true);
	});

	it('gives a route-bound field no error summary entry: its message stands alone', () => {
		const fields: FormField[] = [expense, { name: 'reason', kind: 'text', required: true }];
		expect(formErrorItemsOf(fields, { expense: 'Not found.', reason: 'REASON is required' })).toEqual([
			{ field: 'reason', text: 'REASON is required' },
			{ field: null, text: 'Not found.' }
		]);
	});
});

describe('fieldAnchorOf', () => {
	it('gives the control of a field a stable id the error summary links to', () => {
		expect(fieldAnchorOf('amount')).toBe('field-amount');
		expect(fieldAnchorOf('address.city')).toBe('field-address.city');
	});
});

describe('money exactness', () => {
	it('accepts an amount within the currency decimals and refuses one with more decimals', () => {
		expect(isMoneyExact({ amount: '10.50', currency: 'EUR' })).toBe(true);
		expect(isMoneyExact({ amount: '10.505', currency: 'EUR' })).toBe(false);
		expect(isMoneyExact({ amount: '100.5', currency: 'JPY' })).toBe(false);
	});

	it('refuses a money draft with more decimals than its currency and keeps the amount text as typed', () => {
		const fields: FormField[] = [{ name: 'price', kind: 'money', required: true }];
		const draft = { price: { amount: '10.005', currency: 'EUR' } };
		const messages = { required: (label: string) => `${label} is required`, invalid: (label: string) => `${label} is not valid` };
		expect(validationErrorsOf(fields, draft, (name) => name.toUpperCase(), messages)).toEqual({
			price: 'PRICE is not valid'
		});
		expect(draft.price.amount).toBe('10.005');
	});
});

describe('file and list values', () => {
	const receipt: UploadedFile = { name: 'receipt.pdf', size: 2048, type: 'application/pdf', id: 'stored-1' };

	it('reads a file as a value and an absent file as no value', () => {
		expect(isEmptyValue(receipt)).toBe(false);
		expect(isEmptyValue(null)).toBe(true);
		expect(fileValueOf(receipt)).toBe(receipt);
		expect(fileValueOf('')).toBeNull();
	});

	it('reads a list of lines as lines, and an empty list as lines with no line', () => {
		const lines = [{ [lineIdKey]: 'line-1', amount: '1.00' }];
		expect(isLinesValue(lines)).toBe(true);
		expect(isLinesValue([])).toBe(true);
		expect(isLinesValue(['email'])).toBe(false);
		expect(linesValueOf(lines)).toBe(lines);
		expect(linesValueOf('')).toEqual([]);
		expect(isEmptyValue([])).toBe(true);
		expect(isEmptyValue(lines)).toBe(false);
	});

	it('keeps a choice list as the chosen values', () => {
		expect(listValueOf(['email', 'post'])).toEqual(['email', 'post']);
		expect(listValueOf([{ [lineIdKey]: 'line-1' }])).toEqual([]);
	});

	it('compares a file by its fields and a list by its cells, ignoring the hidden line id', () => {
		expect(draftChanged({ file: receipt }, { file: { ...receipt } })).toBe(false);
		expect(draftChanged({ file: receipt }, { file: { ...receipt, size: 4096 } })).toBe(true);
		expect(draftChanged({ file: null }, { file: receipt })).toBe(true);
		const before = { lines: [{ [lineIdKey]: 'line-1', amount: '1.00' }] };
		expect(draftChanged(before, { lines: [{ [lineIdKey]: 'line-9', amount: '1.00' }] })).toBe(false);
		expect(draftChanged(before, { lines: [{ [lineIdKey]: 'line-1', amount: '2.00' }] })).toBe(true);
		expect(draftChanged(before, { lines: [] })).toBe(true);
	});
});

describe('uploadRulesOf', () => {
	it('takes the content types as the accept list and the maximum size in bytes', () => {
		expect(uploadRulesOf({ name: 'receipt', kind: 'file', required: false, contentTypes: ['application/pdf'], maxSize: 5000000 })).toEqual({
			accept: ['application/pdf'],
			maxBytes: 5000000
		});
	});

	it('accepts any type and has no size limit when the record gives neither', () => {
		expect(uploadRulesOf({ name: 'receipt', kind: 'file', required: false })).toEqual({
			accept: [],
			maxBytes: Number.POSITIVE_INFINITY
		});
	});
});

describe('lineColumnsOf', () => {
	it('maps each nested record type to its column kind and keeps the required flag', () => {
		const field: FormField = {
			name: 'lines',
			kind: 'list',
			required: false,
			item: {
				name: 'line',
				kind: 'object',
				required: false,
				fields: [
					{ name: 'description', kind: 'text', required: true },
					{ name: 'contact', kind: 'email', required: false },
					{ name: 'quantity', kind: 'integer', required: true },
					{ name: 'amount', kind: 'money', required: true },
					{ name: 'rate', kind: 'decimal', required: false },
					{ name: 'category', kind: 'choice', required: false, choices: ['travel', 'meals'] },
					{ name: 'tags', kind: 'choice', required: false, multiple: true, choices: ['a', 'b'] },
					{ name: 'when', kind: 'date', required: false }
				]
			}
		};
		expect(lineColumnsOf(field)).toEqual([
			{ name: 'description', kind: 'text', required: true },
			{ name: 'contact', kind: 'text', required: false },
			{ name: 'quantity', kind: 'quantity', required: true },
			{ name: 'amount', kind: 'money', required: true },
			{ name: 'rate', kind: 'money', required: false },
			{ name: 'category', kind: 'choice', required: false, choices: ['travel', 'meals'] },
			{ name: 'tags', kind: 'text', required: false },
			{ name: 'when', kind: 'text', required: false }
		]);
	});

	it('gives no columns for a list with no item fields', () => {
		expect(lineColumnsOf({ name: 'lines', kind: 'list', required: false })).toEqual([]);
	});
});

describe('line validation', () => {
	const messages = {
		required: (label: string) => `${label} is required`,
		invalid: (label: string) => `${label} is not valid`
	};
	const labelOf = (name: string) => name;
	const lines: FormField = {
		name: 'lines',
		kind: 'list',
		required: true,
		item: {
			name: 'line',
			kind: 'object',
			required: false,
			fields: [
				{ name: 'description', kind: 'text', required: true },
				{ name: 'amount', kind: 'money', required: true }
			]
		}
	};
	const errorText = {
		required: 'Enter a value',
		'invalid-amount': 'Enter an amount, such as 12.50',
		'too-many-decimals': 'Fewer decimals',
		negative: 'Positive only',
		'invalid-quantity': 'Whole number'
	};
	const checks = { lines: { currency: 'EUR', errors: errorText } };

	it('names a required list that holds no line, and passes one that holds a line', () => {
		expect(validationErrorsOf([lines], { lines: [] }, labelOf, messages)).toEqual({ lines: 'lines is required' });
		expect(
			validationErrorsOf([lines], { lines: [{ [lineIdKey]: 'line-1', description: 'Taxi', amount: '12.50' }] }, labelOf, {
				...messages,
				lines: lineValidationsOf({ lines: { currency: 'EUR', labels: { errors: errorText } } })
			})
		).toEqual({});
	});

	it('keys each failed cell by its cell key and names its column and line in the message', () => {
		const rows = [
			{ [lineIdKey]: 'line-1', description: 'Taxi', amount: '12.50' },
			{ [lineIdKey]: 'line-2', description: '', amount: 'x' }
		];
		expect(validationErrorsOf([lines], { lines: rows }, labelOf, { ...messages, lines: checks })).toEqual({
			'lines.1.description': 'lines.description, line 2: Enter a value',
			'lines.1.amount': 'lines.amount, line 2: Enter an amount, such as 12.50'
		});
	});

	it('builds the cell keys and parses them back, and returns no parts for a key that names no cell', () => {
		expect(lineCellKeyOf('lines', 2, 'amount')).toBe('lines.2.amount');
		expect(lineCellOf('lines.2.amount')).toEqual({ field: 'lines', row: 2, column: 'amount' });
		expect(lineCellOf('address.city')).toBeNull();
		expect(lineCellOf('title')).toBeNull();
	});

	it('reads the cell errors of one list and leaves the other keys out', () => {
		const errors = { 'lines.0.amount': 'bad', 'other.1.amount': 'elsewhere', lines: 'required' };
		expect(lineErrorsOf(errors, 'lines')).toEqual([{ rowIndex: 0, column: 'amount', message: 'bad' }]);
	});

	it('lists a failed cell in the summary under its list, and the message by its cell key', () => {
		const items = formErrorItemsOf([lines], { 'lines.0.amount': 'bad amount' });
		expect(items).toEqual([{ field: 'lines', text: 'bad amount', cell: { row: 0, column: 'amount' } }]);
		expect(messagesByFieldOf(items)).toEqual({ 'lines.0.amount': 'bad amount' });
	});
});

describe('payloadOf', () => {
	it('removes the hidden line id and keeps the cells, the file and the other values', () => {
		const file: UploadedFile = { name: 'receipt.pdf', size: 1, type: 'application/pdf' };
		expect(
			payloadOf({
				title: 'Taxi',
				file,
				lines: [{ [lineIdKey]: 'line-1', description: 'Taxi', amount: '12.50' }],
				tags: ['email']
			})
		).toEqual({
			title: 'Taxi',
			file,
			lines: [{ description: 'Taxi', amount: '12.50' }],
			tags: ['email']
		});
	});
});

describe('summaryTargetOf', () => {
	const lines: FormField = {
		name: 'lines',
		kind: 'list',
		required: false,
		item: {
			name: 'line',
			kind: 'object',
			required: false,
			fields: [
				{ name: 'description', kind: 'text', required: true },
				{ name: 'quantity', kind: 'integer', required: true },
				{ name: 'amount', kind: 'money', required: true }
			]
		}
	};
	const fields: FormField[] = [{ name: 'title', kind: 'text', required: true }, lines];

	it('links a field entry to its anchor, and a null entry to no element', () => {
		expect(summaryTargetOf(fields, { field: 'title', text: 'Enter a title' })).toBe('field-title');
		expect(summaryTargetOf(fields, { field: null, text: 'Try again later.' })).toBeNull();
	});

	it('links a cell entry to the cell at its row and at its column place in the list', () => {
		expect(summaryTargetOf(fields, { field: 'lines', text: 'bad', cell: { row: 0, column: 'amount' } })).toBe(
			'field-lines-cell-0-2'
		);
		expect(summaryTargetOf(fields, { field: 'lines', text: 'bad', cell: { row: 3, column: 'quantity' } })).toBe(
			'field-lines-cell-3-1'
		);
	});

	it('falls back to the list anchor for a cell of a column the list does not have', () => {
		expect(summaryTargetOf(fields, { field: 'lines', text: 'bad', cell: { row: 0, column: 'unknown' } })).toBe('field-lines');
	});
});

describe('date-time values', () => {
	const field: FormField = { name: 'remindAt', kind: 'date-time', required: false };
	const requiredField: FormField = { name: 'remindAt', kind: 'date-time', required: true };
	const messages = {
		required: (label: string) => `${label} is required`,
		invalid: (label: string) => `${label} is not valid`
	};
	const labelOf = (name: string) => name.toUpperCase();

	it('accepts an ISO 8601 instant with its offset, and an empty value', () => {
		expect(isInstantText('2026-12-14T09:30:00+01:00')).toBe(true);
		expect(isInstantText('2026-01-15T09:00:00-05:00')).toBe(true);
		expect(isInstantText('2026-12-14T08:30:00Z')).toBe(true);
		expect(isWellFormed(field, '2026-12-14T09:30:00+01:00')).toBe(true);
		expect(isWellFormed(field, '')).toBe(true);
	});

	it('refuses text without an offset, text with a space for the T, and a month that does not exist', () => {
		expect(isInstantText('2026-12-14T09:30:00')).toBe(false);
		expect(isInstantText('2026-12-14 09:30:00+01:00')).toBe(false);
		expect(isInstantText('2026-13-01T09:30:00Z')).toBe(false);
		expect(isWellFormed(field, '2026-12-14T09:30:00')).toBe(false);
	});

	it('refuses null, which means the wall time does not resolve, even when the field is optional', () => {
		expect(isWellFormed(field, null)).toBe(false);
		expect(validationErrorsOf([field], { remindAt: null }, labelOf, messages)).toEqual({
			remindAt: 'REMINDAT is not valid'
		});
	});

	it('names a required field that holds null or an empty value with the required message', () => {
		expect(validationErrorsOf([requiredField], { remindAt: null }, labelOf, messages)).toEqual({
			remindAt: 'REMINDAT is required'
		});
		expect(validationErrorsOf([requiredField], { remindAt: '' }, labelOf, messages)).toEqual({
			remindAt: 'REMINDAT is required'
		});
	});

	it('passes an optional field that is empty and a required field that holds an instant', () => {
		expect(validationErrorsOf([field], { remindAt: '' }, labelOf, messages)).toEqual({});
		expect(validationErrorsOf([requiredField], { remindAt: '2026-10-25T02:30:00+02:00' }, labelOf, messages)).toEqual({});
	});

	it('counts a changed instant as a change of the draft, and a null as a change from an empty value', () => {
		expect(draftChanged({ remindAt: '2026-10-25T02:30:00+02:00' }, { remindAt: '2026-10-25T02:30:00+01:00' })).toBe(true);
		expect(draftChanged({ remindAt: '' }, { remindAt: null })).toBe(true);
		expect(draftChanged({ remindAt: '' }, { remindAt: '' })).toBe(false);
	});
});

describe('screen contract entries', () => {
	it('states a form, a report and a workbench branch in the shapes the page templates read', () => {
		const category: ScreenFormField = { name: 'category', kind: 'choice', required: true, choices: ['travel', 'meals'] };
		const form: FormContractEntry = { command: 'spending.submit-expense', fields: [category] };
		const report: ReportContractEntry = {
			query: 'spending.spend-by-category',
			parameters: [category],
			columns: [{ name: 'category', kind: 'text' }],
			exports: ['csv']
		};
		const mode: WorkbenchModeEntry = { name: 'review', label: 'Review', offers: ['spending.approve-expense'] };
		expect(form.command).toBe('spending.submit-expense');
		expect(form.fields).toEqual([category]);
		expect(report.query).toBe('spending.spend-by-category');
		expect(report.columns).toEqual([{ name: 'category', kind: 'text' }]);
		expect(mode.offers).toEqual(['spending.approve-expense']);
	});

	it('reads a screen form field through the form helpers exactly as a form field', () => {
		const category: ScreenFormField = { name: 'category', kind: 'choice', required: true, choices: ['travel', 'meals'] };
		expect(controlOf(category)).toBe('radio-group');
		expect(isWellFormed(category, 'meals')).toBe(true);
		expect(isWellFormed(category, 'lodging')).toBe(false);
	});
});
