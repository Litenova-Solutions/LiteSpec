// The seeded Claimwick expense set the Pages gallery draws. It is the same
// set on every run, so a golden image changes only when the gallery or a
// UI Registry item changes. Amounts are exact decimal text in one currency.

import type { TargetField } from '#blocks/import-helpers.js';

export type ExpenseStatus ='Draft' | 'Submitted' | 'Approved' | 'Returned';

export interface SeedExpense {
	id: string;
	title: string;
	category: string;
	date: string;
	amount: string;
	status: ExpenseStatus;
}

export const SEED_CURRENCY = 'USD';

/** The month before the seed, for the period comparison. */
export const PREVIOUS_MONTH_TOTALS = { total: '1410.00', approved: '905.00' } as const;

export const SEED_EXPENSES: readonly SeedExpense[] = [
	{ id: 'exp-001', title: 'Client lunch, Lisbon', category: 'Meals', date: '3 Nov 2026', amount: '84.20', status: 'Approved' },
	{ id: 'exp-002', title: 'Train to Porto', category: 'Travel', date: '5 Nov 2026', amount: '39.90', status: 'Submitted' },
	{ id: 'exp-003', title: 'Hotel, Porto (two nights)', category: 'Travel', date: '6 Nov 2026', amount: '412.00', status: 'Submitted' },
	{ id: 'exp-004', title: 'Laptop charger', category: 'Equipment', date: '10 Nov 2026', amount: '58.75', status: 'Returned' },
	{ id: 'exp-005', title: 'Conference ticket', category: 'Training', date: '12 Nov 2026', amount: '650.00', status: 'Approved' },
	{ id: 'exp-006', title: 'Taxi to airport', category: 'Travel', date: '14 Nov 2026', amount: '27.35', status: 'Draft' },
	{ id: 'exp-007', title: 'Team dinner', category: 'Meals', date: '18 Nov 2026', amount: '236.40', status: 'Approved' },
	{ id: 'exp-008', title: 'Printer toner', category: 'Office', date: '20 Nov 2026', amount: '119.99', status: 'Draft' }
];

export type Trend = 'up' | 'down' | 'flat';

/**
 * Parses exact decimal text with two places into whole cents.
 * @param text the amount, such as "84.20".
 * @returns the amount in cents.
 * @throws when the text is not a non-negative amount with two places.
 */
export function toCents(text: string): number {
	const match = /^(\d+)\.(\d{2})$/.exec(text);
	if (match === null) {
		throw new Error(`Not an amount with two decimal places: ${text}`);
	}
	return Number(match[1]) * 100 + Number(match[2]);
}

/**
 * Formats whole cents as exact decimal text with two places.
 * @param cents the amount in cents, zero or more.
 * @returns the decimal text, such as "1628.59".
 */
export function fromCents(cents: number): string {
	return `${Math.floor(cents / 100)}.${String(cents % 100).padStart(2, '0')}`;
}

export interface ExpenseTotals {
	total: string;
	approved: string;
	awaiting: string;
	awaitingCount: number;
	drafts: number;
}

/**
 * Sums the expenses the summary strip shows.
 * @param rows the expenses in view.
 * @returns the total, the approved and awaiting-approval sums, and the draft count.
 */
export function totalsOf(rows: readonly SeedExpense[]): ExpenseTotals {
	let total = 0;
	let approved = 0;
	let awaiting = 0;
	let awaitingCount = 0;
	let drafts = 0;
	for (const row of rows) {
		const cents = toCents(row.amount);
		total += cents;
		if (row.status === 'Approved') approved += cents;
		if (row.status === 'Submitted') {
			awaiting += cents;
			awaitingCount += 1;
		}
		if (row.status === 'Draft') drafts += 1;
	}
	return {
		total: fromCents(total),
		approved: fromCents(approved),
		awaiting: fromCents(awaiting),
		awaitingCount,
		drafts
	};
}

/**
 * Says whether a figure rose, fell or held against an earlier one.
 * @param current the current amount as decimal text.
 * @param previous the earlier amount as decimal text.
 * @returns up, down or flat.
 */
export function trendOf(current: string, previous: string): Trend {
	const difference = toCents(current) - toCents(previous);
	if (difference > 0) return 'up';
	if (difference < 0) return 'down';
	return 'flat';
}

export interface CategoryShare {
	category: string;
	amount: string;
	sharePercent: number;
}

/**
 * Totals each category and its share of the whole, largest first. A share is
 * rounded to one decimal place of a percent.
 * @param rows the expenses in view.
 * @returns the categories, largest total first, ties in name order.
 */
export function categoryTotals(rows: readonly SeedExpense[]): CategoryShare[] {
	const sums = new Map<string, number>();
	let grand = 0;
	for (const row of rows) {
		const cents = toCents(row.amount);
		sums.set(row.category, (sums.get(row.category) ?? 0) + cents);
		grand += cents;
	}
	return [...sums.entries()]
		.sort(([nameA, centsA], [nameB, centsB]) => centsB - centsA || nameA.localeCompare(nameB))
		.map(([category, cents]) => ({
			category,
			amount: fromCents(cents),
			sharePercent: grand === 0 ? 0 : Math.round((cents * 1000) / grand) / 10
		}));
}

// The CSV file the import wizard reads: Dutch headers, semicolon delimiter, EUR amounts with two places.
// It holds one quoted field with a line break, and three planted row errors: a decimal amount with three
// places (row 4), a date that is not a day (row 5) and a category that is not one of the choices (row 6).
export const SEED_IMPORT_CSV = [
	'Omschrijving;Bedrag;Datum;Categorie;Bon',
	'Client lunch, Lisbon;84.20;03-11-2026;Meals;RCT-2001',
	'"Trein naar Porto',
	'retour, tweede klas";39.90;05-11-2026;Travel;',
	'Hotel Porto (two nights);412.00;06-11-2026;Travel;RCT-2002',
	'Laptop charger;58.755;10-11-2026;Equipment;',
	'Conference ticket;650.00;31-02-2026;Training;',
	'Printer toner;119.99;20-11-2026;Telephone;'
].join('\n');

// The fields the import fills, and the header names each one matches. The choices of the category are the seeded categories.
export const SEED_IMPORT_TARGETS: readonly TargetField[] = [
	{ name: 'description', kind: 'text', required: true, aliases: ['Omschrijving'] },
	{ name: 'amount', kind: 'money', required: true, aliases: ['Bedrag'] },
	{ name: 'spentOn', kind: 'date', required: true, aliases: ['Datum'] },
	{ name: 'category', kind: 'choice', required: false, choices: [...new Set(SEED_EXPENSES.map((row) => row.category))], aliases: ['Categorie'] },
	{ name: 'receipt', kind: 'text', required: false, aliases: ['Bon'] }
];

// The December reimbursement statement and the expense entries it settles. Amounts are exact decimal text in EUR.
// The lines cover one exact pair, one line split over two entries, one near miss that must not suggest (76.40
// against 76.04), and one line with no entry.
export const SEED_STATEMENT_LINES = [
	{ id: 'bank-taxi', date: '2026-12-02', reference: 'Reimbursement NL-4471 taxi airport', amount: '48.90', currency: 'EUR' },
	{ id: 'bank-hotel', date: '2026-12-03', reference: 'Hotel Zeeland two nights', amount: '182.00', currency: 'EUR' },
	{ id: 'bank-dinner', date: '2026-12-05', reference: 'Client dinner Amsterdam', amount: '76.40', currency: 'EUR' },
	{ id: 'bank-charge', date: '2026-12-11', reference: 'Bank charge', amount: '9.99', currency: 'EUR' }
] as const;

export const SEED_LEDGER_ENTRIES = [
	{ id: 'exp-taxi', date: '2026-12-02', reference: 'Taxi from the airport', amount: '48.90', currency: 'EUR', account: 'Travel' },
	{ id: 'exp-hotel-1', date: '2026-12-03', reference: 'Hotel, night 1', amount: '91.00', currency: 'EUR', account: 'Lodging' },
	{ id: 'exp-hotel-2', date: '2026-12-04', reference: 'Hotel, night 2', amount: '91.00', currency: 'EUR', account: 'Lodging' },
	{ id: 'exp-dinner', date: '2026-12-05', reference: 'Client dinner', amount: '76.04', currency: 'EUR', account: 'Meals' },
	{ id: 'exp-parking', date: '2026-12-10', reference: 'Parking fee Rotterdam', amount: '12.00', currency: 'EUR', account: 'Travel' }
] as const;
