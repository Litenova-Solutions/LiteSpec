<script lang="ts">
	import LineItemsEditor, { type LineItemsEditorError, type LineItemsEditorLabels } from '#blocks/LineItemsEditor.svelte';
	import type { LineItem, LineItemColumn } from '#blocks/line-items-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');

	// The expense columns: a description, a category choice, a whole quantity, a unit amount and a line amount in EUR.
	const expenseColumns: LineItemColumn[] = [
		{ name: 'description', kind: 'text', required: true, width: 'wide' },
		{ name: 'category', kind: 'choice', required: true, choices: ['Travel', 'Meals', 'Lodging'], width: 'narrow' },
		{ name: 'quantity', kind: 'quantity', required: true, width: 'narrow' },
		{ name: 'unitAmount', kind: 'money', required: true },
		{ name: 'lineAmount', kind: 'money', required: true }
	];
	const journalColumns: LineItemColumn[] = [
		{ name: 'account', kind: 'text', required: true, width: 'wide' },
		{ name: 'debit', kind: 'money' },
		{ name: 'credit', kind: 'money' }
	];

	const longDescription = 'Taxi from the airport to the client site, with the waiting fee for the second visit';

	function initialReadyRows(): LineItem[] {
		return [
			{ description: stress ? longDescription : 'Taxi from the airport', category: 'Travel', quantity: '1', unitAmount: '42.00', lineAmount: '42.00' },
			{ description: 'Dinner with the client', category: 'Meals', quantity: '2', unitAmount: '18.50', lineAmount: '37.00' },
			{ description: 'Hotel, one night', category: 'Lodging', quantity: '1', unitAmount: '129.90', lineAmount: '129.90' }
		];
	}

	let readyRows = $state<LineItem[]>(initialReadyRows());
	let emptyRows = $state<LineItem[]>([]);
	let errorRows = $state<LineItem[]>([
		{ description: 'Train ticket', category: 'Travel', quantity: '1', unitAmount: '61.20', lineAmount: '61.20' },
		{ description: '', category: 'Meals', quantity: '0', unitAmount: '12,5', lineAmount: '1.234' }
	]);
	let maxRows = $state<LineItem[]>([
		{ description: 'Parking', category: 'Travel', quantity: '1', unitAmount: '9.00', lineAmount: '9.00' },
		{ description: 'Lunch', category: 'Meals', quantity: '1', unitAmount: '14.00', lineAmount: '14.00' },
		{ description: 'Coffee', category: 'Meals', quantity: '3', unitAmount: '3.20', lineAmount: '9.60' }
	]);
	let disabledRows = $state<LineItem[]>([
		{ description: 'Hotel, two nights', category: 'Lodging', quantity: '2', unitAmount: '110.00', lineAmount: '220.00' }
	]);
	let longRows = $state<LineItem[]>(
		Array.from({ length: 12 }, (_, index) => ({
			description: `Line ${index + 1}`,
			category: index % 2 === 0 ? 'Travel' : 'Meals',
			quantity: '1',
			unitAmount: `${index + 1}.10`,
			lineAmount: `${index + 1}.10`
		}))
	);
	let journalRows = $state<LineItem[]>([
		{ account: 'Travel expense', debit: '100.00', credit: '' },
		{ account: 'Bank', debit: '', credit: '99.99' }
	]);

	// Labels by locale. Every visible word of the editor comes from here.
	const labels = $derived<LineItemsEditorLabels>(
		nl
			? {
					caption: 'Declaratieregels',
					columns: { description: 'Omschrijving', category: 'Categorie', quantity: 'Aantal', unitAmount: 'Stuksprijs', lineAmount: 'Bedrag', account: 'Rekening', debit: 'Debet', credit: 'Credit' },
					cellName: (header, line) => `${header}, regel ${line}`,
					add: 'Regel toevoegen',
					remove: (line) => `Regel ${line} verwijderen`,
					moveUp: (line) => `Regel ${line} omhoog`,
					moveDown: (line) => `Regel ${line} omlaag`,
					total: 'Totaal',
					debit: 'Debet',
					credit: 'Credit',
					difference: 'Verschil',
					balanced: 'In balans',
					outOfBalance: (amount) => `Niet in balans, verschil ${amount}`,
					skipped: (count) => (count === 1 ? '1 cel telt niet mee in het totaal.' : `${count} cellen tellen niet mee in het totaal.`),
					errors: {
						required: 'Vul dit veld in.',
						'invalid-amount': 'Vul een bedrag in.',
						'too-many-decimals': 'Te veel decimalen voor deze valuta.',
						negative: 'Een negatief bedrag is hier niet toegestaan.',
						'invalid-quantity': 'Vul een geheel getal van 1 of meer in.'
					},
					removed: (line) => `Regel ${line} verwijderd.`,
					undo: 'Ongedaan maken',
					empty: 'Nog geen regels.',
					maxReached: (max) => `Maximaal ${max} regels.`,
					choose: 'Kies',
					none: 'Geen bedrag'
				}
			: {
					caption: 'Expense lines',
					columns: { description: 'Description', category: 'Category', quantity: 'Quantity', unitAmount: 'Unit amount', lineAmount: 'Line amount', account: 'Account', debit: 'Debit', credit: 'Credit' },
					cellName: (header, line) => `${header}, line ${line}`,
					add: 'Add line',
					remove: (line) => `Remove line ${line}`,
					moveUp: (line) => `Move line ${line} up`,
					moveDown: (line) => `Move line ${line} down`,
					total: 'Total',
					debit: 'Debit',
					credit: 'Credit',
					difference: 'Difference',
					balanced: 'Balanced',
					outOfBalance: (amount) => `Out of balance by ${amount}`,
					skipped: (count) => (count === 1 ? '1 cell is not in the total.' : `${count} cells are not in the total.`),
					errors: {
						required: 'Enter a value.',
						'invalid-amount': 'Enter an amount.',
						'too-many-decimals': 'Too many decimals for this currency.',
						negative: 'A negative amount is not allowed here.',
						'invalid-quantity': 'Enter a whole number of 1 or more.'
					},
					removed: (line) => `Line ${line} removed.`,
					undo: 'Undo',
					empty: 'No lines yet.',
					maxReached: (max) => `Up to ${max} lines.`,
					choose: 'Choose',
					none: 'No amount'
				}
	);

	// A server refusal, drawn beside the line amount of the second line, next to its local errors.
	const serverErrors = $derived<LineItemsEditorError[]>([
		{ rowIndex: 0, column: 'lineAmount', message: nl ? 'Bedragen boven EUR 25,00 vragen om een bon.' : 'Amounts above EUR 25.00 need a receipt.' }
	]);

	let lastChange = $state('');
</script>

<div class="grid gap-6">
	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Gereed' : 'Ready'}</h3>
		<LineItemsEditor
			columns={expenseColumns}
			bind:rows={readyRows}
			currency="EUR"
			totalColumn="lineAmount"
			minRows={1}
			maxRows={6}
			reorderable
			{labels}
			{locale}
			onChange={() => (lastChange = nl ? 'Regels gewijzigd.' : 'Lines changed.')}
		/>
		{#if lastChange !== ''}
			<p class="text-sm" aria-live="polite">{lastChange}</p>
		{/if}
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Leeg' : 'Empty'}</h3>
		<LineItemsEditor columns={expenseColumns} bind:rows={emptyRows} currency="EUR" totalColumn="lineAmount" maxRows={6} {labels} {locale} />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Met fouten' : 'With errors'}</h3>
		<LineItemsEditor columns={expenseColumns} bind:rows={errorRows} currency="EUR" totalColumn="lineAmount" errors={serverErrors} {labels} {locale} />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Maximum' : 'At maximum'}</h3>
		<LineItemsEditor columns={expenseColumns} bind:rows={maxRows} currency="EUR" totalColumn="lineAmount" maxRows={3} {labels} {locale} />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Uitgeschakeld' : 'Disabled'}</h3>
		<LineItemsEditor columns={expenseColumns} bind:rows={disabledRows} currency="EUR" totalColumn="lineAmount" disabled {labels} {locale} />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Twaalf regels' : 'Twelve lines'}</h3>
		<LineItemsEditor columns={expenseColumns} bind:rows={longRows} currency="EUR" totalColumn="lineAmount" maxRows={20} {labels} {locale} />
	</section>

	<section class="grid min-w-0 gap-2">
		<h3 class="text-sm font-medium">{nl ? 'Journaal' : 'Journal'}</h3>
		<LineItemsEditor
			columns={journalColumns}
			bind:rows={journalRows}
			currency="EUR"
			balance={{ debit: 'debit', credit: 'credit' }}
			{labels}
			{locale}
		/>
	</section>
</div>
