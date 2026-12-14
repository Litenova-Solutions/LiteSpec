import { describe, expect, it } from 'vitest';
import {
	choiceLabelOf,
	fieldAnchorOf,
	fieldDefinitionOf,
	inputModeOf,
	inputTypeOf,
	labelFor,
	listValueOf,
	moneyFromDraft,
	moneyPartsOf,
	moneyPreviewOf,
	namesPartAsWord,
	textValueOf,
	toggledChoicesOf,
	type FormField
} from '#blocks/template-helpers.js';

const fields: FormField[] = [
	{ name: 'title', kind: 'text', required: true },
	{
		name: 'address',
		kind: 'object',
		required: false,
		fields: [{ name: 'city', kind: 'text', required: false }]
	}
];

describe('fieldAnchorOf', () => {
	it('keeps the field- prefix by default, so the error summary links to the same ids as before', () => {
		expect(fieldAnchorOf('email')).toBe('field-email');
		expect(fieldAnchorOf('address.city')).toBe('field-address.city');
	});

	it('takes the form prefix, so two forms on one page never share an id', () => {
		expect(fieldAnchorOf('email', 'billing-')).toBe('billing-email');
		expect(fieldAnchorOf('email', '')).toBe('email');
	});
});

describe('labelFor', () => {
	it('gives the route label when there is one, and the last name part of a nested path when there is none', () => {
		expect(labelFor('title', 'Title')).toBe('Title');
		expect(labelFor('address.city', undefined)).toBe('city');
	});

	it('keeps a name with no dot whole when the route gives no label', () => {
		expect(labelFor('title', undefined)).toBe('title');
	});
});

describe('fieldDefinitionOf', () => {
	it('finds a top-level field and a nested field through its parent object', () => {
		expect(fieldDefinitionOf(fields, 'title').kind).toBe('text');
		expect(fieldDefinitionOf(fields, 'address.city').name).toBe('city');
	});

	it('gives a text field with no choices for a key no field has, or a nested key its parent lacks', () => {
		expect(fieldDefinitionOf(fields, 'missing')).toEqual({ name: 'missing', kind: 'text', required: false });
		expect(fieldDefinitionOf(fields, 'address.zip')).toEqual({ name: 'address.zip', kind: 'text', required: false });
	});
});

describe('textValueOf and listValueOf', () => {
	it('reads a text value and a list value, as they are', () => {
		expect(textValueOf('Taxi')).toBe('Taxi');
		expect(listValueOf(['email', 'chat'])).toEqual(['email', 'chat']);
	});

	it('reads nothing for a value of the other shape, and an empty text as empty', () => {
		expect(textValueOf(true)).toBe('');
		expect(textValueOf(undefined)).toBe('');
		expect(textValueOf('')).toBe('');
		expect(listValueOf('email')).toEqual([]);
		expect(listValueOf(undefined)).toEqual([]);
	});
});

describe('choiceLabelOf', () => {
	it('gives the route text for a choice, and the value itself when the route gives none', () => {
		expect(choiceLabelOf({ low: 'Low' }, 'low')).toBe('Low');
		expect(choiceLabelOf({ low: 'Low' }, 'high')).toBe('high');
		expect(choiceLabelOf(undefined, 'high')).toBe('high');
	});
});

describe('moneyPartsOf', () => {
	it('splits a money value into its amount and currency', () => {
		expect(moneyPartsOf({ amount: '12.50', currency: 'EUR' })).toEqual({ amount: '12.50', currency: 'EUR' });
	});

	it('gives two empty parts for a value that holds no money', () => {
		expect(moneyPartsOf(null)).toEqual({ amount: '', currency: '' });
		expect(moneyPartsOf(undefined)).toEqual({ amount: '', currency: '' });
		expect(moneyPartsOf('12.50')).toEqual({ amount: '', currency: '' });
	});
});

describe('moneyFromDraft', () => {
	it('trims both parts and upper-cases the currency once both are filled', () => {
		expect(moneyFromDraft({ amount: ' 12.50 ', currency: ' eur ' })).toEqual({ amount: '12.50', currency: 'EUR' });
	});

	it('is no value while either part is blank, including a part that holds only spaces', () => {
		expect(moneyFromDraft({ amount: '', currency: 'EUR' })).toBeNull();
		expect(moneyFromDraft({ amount: '1', currency: '   ' })).toBeNull();
	});
});

describe('moneyPreviewOf', () => {
	it('formats a money value in the entry point pattern', () => {
		const preview = moneyPreviewOf({ amount: '12.50', currency: 'EUR' }, 'code-and-the-currency-s-own-decimals');
		expect(preview).toContain('12.50');
	});

	it('shows no preview for a value that holds no money, or an amount with more decimals than the currency carries', () => {
		expect(moneyPreviewOf('12.50', 'code-and-the-currency-s-own-decimals')).toBeUndefined();
		expect(moneyPreviewOf(null, 'code-and-the-currency-s-own-decimals')).toBeUndefined();
		expect(moneyPreviewOf({ amount: '12.345', currency: 'EUR' }, 'code-and-the-currency-s-own-decimals')).toBeUndefined();
	});

	it('formats in the given locale, and with the English separators when no locale is given', () => {
		expect(moneyPreviewOf({ amount: '1250.00', currency: 'EUR' }, 'code-and-the-currency-s-own-decimals', 'nl-NL')).toBe('EUR 1.250,00');
		expect(moneyPreviewOf({ amount: '1250.00', currency: 'EUR' }, 'code-and-the-currency-s-own-decimals')).toBe('EUR 1,250.00');
	});
});

describe('namesPartAsWord', () => {
	it('matches a part that is the whole label, a word in the label, or a word before punctuation', () => {
		expect(namesPartAsWord('Amount', 'Amount')).toBe(true);
		expect(namesPartAsWord('Total amount', 'Amount')).toBe(true);
		expect(namesPartAsWord('Line Amount (EUR)', 'Amount')).toBe(true);
	});

	it('does not match a label that names no such part, or the part inside a longer word', () => {
		expect(namesPartAsWord('Net', 'Amount')).toBe(false);
		expect(namesPartAsWord('Paramount', 'Amount')).toBe(false);
	});
});

describe('toggledChoicesOf', () => {
	const choices = ['a', 'b', 'c'];

	it('adds a ticked choice in record order', () => {
		expect(toggledChoicesOf(choices, ['c'], 'b', true)).toEqual(['b', 'c']);
	});

	it('removes a cleared choice and keeps the others in record order', () => {
		expect(toggledChoicesOf(choices, ['a', 'c'], 'a', false)).toEqual(['c']);
		expect(toggledChoicesOf(choices, ['c'], 'c', false)).toEqual([]);
	});

	it('returns no choice when the record offers none', () => {
		expect(toggledChoicesOf([], ['a'], 'a', true)).toEqual([]);
	});
});

describe('inputTypeOf and inputModeOf', () => {
	it('gives an email input for an email, a local date and time input for a date-time, and text otherwise', () => {
		expect(inputTypeOf({ name: 'mail', kind: 'email', required: false })).toBe('email');
		expect(inputTypeOf({ name: 'sent', kind: 'date-time', required: false })).toBe('datetime-local');
		expect(inputTypeOf({ name: 'amount', kind: 'decimal', required: false })).toBe('text');
	});

	it('gives numeric for an integer, decimal for a decimal, and no mode for text', () => {
		expect(inputModeOf({ name: 'count', kind: 'integer', required: false })).toBe('numeric');
		expect(inputModeOf({ name: 'amount', kind: 'decimal', required: false })).toBe('decimal');
		expect(inputModeOf({ name: 'title', kind: 'text', required: false })).toBeUndefined();
	});
});
