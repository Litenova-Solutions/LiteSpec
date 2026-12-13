<script lang="ts">
	import ReconciliationMatcher, {
		type LedgerEntry,
		type Match,
		type ReconciliationMatcherLabels,
		type StatementLine
	} from '#blocks/ReconciliationMatcher.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const english: ReconciliationMatcherLabels = {
		caption: 'Reimbursement statement and expense entries',
		lines: 'Statement lines',
		entries: 'Expense entries',
		showLines: 'Statement lines',
		showEntries: 'Expense entries',
		selectedLine: 'Selected line',
		noSelectedLine: 'Select a statement line to see its suggestion.',
		suggested: 'Suggested',
		noSuggestion: 'No entry has this exact amount and currency.',
		matched: 'Matched',
		actions: 'Actions for the selected line',
		accept: 'Accept suggestion',
		match: 'Match selected',
		matchNeedsEntries: 'Select one or more entries to match.',
		matchMixedCurrency: 'The line and the entries have different currencies.',
		matchBlocked: (difference) => `The entries differ from the line by ${difference}.`,
		create: 'Create entry',
		unmatch: 'Unmatch',
		matchedCount: (count) => `${count} lines matched`,
		unmatchedCount: (count) => `${count} lines unmatched`,
		difference: 'Difference',
		differenceMixed: 'Unmatched items in more than one currency.',
		accepted: (reference) => `Accepted the suggestion for ${reference}.`,
		matchedAnnouncement: (reference, count) => `Matched ${reference} to ${count} ${count === 1 ? 'entry' : 'entries'}.`,
		unmatchedAnnouncement: (reference) => `Unmatched ${reference}.`,
		loading: 'Loading the statement.',
		empty: 'Nothing to match.',
		error: 'The statement could not be loaded.',
		none: 'No amount'
	};

	const dutch: ReconciliationMatcherLabels = {
		caption: 'Declaratieafschrift en uitgaven',
		lines: 'Afschriftregels',
		entries: 'Uitgaven',
		showLines: 'Afschriftregels',
		showEntries: 'Uitgaven',
		selectedLine: 'Gekozen regel',
		noSelectedLine: 'Kies een afschriftregel om de suggestie te zien.',
		suggested: 'Voorgesteld',
		noSuggestion: 'Geen uitgave met precies dit bedrag en deze valuta.',
		matched: 'Gekoppeld',
		actions: 'Acties voor de gekozen regel',
		accept: 'Voorstel accepteren',
		match: 'Gekozen koppelen',
		matchNeedsEntries: 'Kies een of meer uitgaven om te koppelen.',
		matchMixedCurrency: 'De regel en de uitgaven hebben verschillende valuta.',
		matchBlocked: (difference) => `De uitgaven wijken met ${difference} af van de regel.`,
		create: 'Uitgave maken',
		unmatch: 'Koppeling verwijderen',
		matchedCount: (count) => `${count} regels gekoppeld`,
		unmatchedCount: (count) => `${count} regels niet gekoppeld`,
		difference: 'Verschil',
		differenceMixed: 'Niet-gekoppelde regels in meer dan een valuta.',
		accepted: (reference) => `Voorstel voor ${reference} geaccepteerd.`,
		matchedAnnouncement: (reference, count) => `${reference} gekoppeld aan ${count} ${count === 1 ? 'uitgave' : 'uitgaven'}.`,
		unmatchedAnnouncement: (reference) => `Koppeling van ${reference} verwijderd.`,
		loading: 'Afschrift wordt geladen.',
		empty: 'Niets om te koppelen.',
		error: 'Het afschrift kon niet worden geladen.',
		none: 'Geen bedrag'
	};

	const labels = $derived(locale === 'nl' ? dutch : english);
	const dateLocale = $derived(locale === 'nl' ? 'nl-NL' : 'en-GB');

	// The long reference is the stress case: a visit with many costs under one statement line.
	function reference(short: string): string {
		return stress ? `${short}, travel, meals and lodging for the whole Rotterdam client visit` : short;
	}

	// Exact pairs, a line split over two entries, a near miss, a currency mismatch, a line with no entry.
	const lines = $derived<StatementLine[]>([
		{ id: 'line-taxi', date: '2026-12-02', reference: reference('Reimbursement NL-4471 taxi airport'), amount: '48.90', currency: 'EUR' },
		{ id: 'line-hotel', date: '2026-12-03', reference: reference('Hotel Zeeland two nights'), amount: '182.00', currency: 'EUR' },
		{ id: 'line-dinner', date: '2026-12-05', reference: 'Client dinner Amsterdam', amount: '76.40', currency: 'EUR' },
		{ id: 'line-train', date: '2026-12-06', reference: 'Train ticket Utrecht', amount: '23.50', currency: 'USD' },
		{ id: 'line-office', date: '2026-12-08', reference: 'Office supplies', amount: '15.00', currency: 'EUR' },
		{ id: 'line-parking', date: '2026-12-09', reference: 'Parking Rotterdam', amount: '12.00', currency: 'EUR' },
		{ id: 'line-bank', date: '2026-12-11', reference: 'Bank charge', amount: '9.99', currency: 'EUR' },
		{ id: 'line-conference', date: '2026-12-12', reference: 'Conference fee', amount: '340.00', currency: 'EUR' }
	]);

	const entries = $derived<LedgerEntry[]>([
		{ id: 'entry-taxi', date: '2026-12-02', reference: 'Taxi from the airport', amount: '48.90', currency: 'EUR', account: 'Travel' },
		{ id: 'entry-hotel-1', date: '2026-12-03', reference: 'Hotel, night 1', amount: '91.00', currency: 'EUR', account: 'Lodging' },
		{ id: 'entry-hotel-2', date: '2026-12-04', reference: 'Hotel, night 2', amount: '91.00', currency: 'EUR', account: 'Lodging' },
		{ id: 'entry-dinner', date: '2026-12-05', reference: 'Client dinner', amount: '76.04', currency: 'EUR', account: 'Meals' },
		{ id: 'entry-train', date: '2026-12-07', reference: 'Train ticket Utrecht', amount: '23.50', currency: 'EUR', account: 'Travel' },
		{ id: 'entry-stationery', date: '2026-12-08', reference: 'Stationery, paper', amount: '15.00', currency: 'EUR', account: 'Office' },
		{ id: 'entry-parking', date: '2026-12-10', reference: 'Parking fee Rotterdam', amount: '12.00', currency: 'EUR', account: 'Travel' },
		{ id: 'entry-cash', date: '2026-11-20', reference: 'Cash advance', amount: '9.99', currency: 'EUR' }
	]);

	// Sixty statement lines, and forty of them with an entry of the same amount, for the scroll and the counts.
	const longLines = Array.from({ length: 60 }, (_, index): StatementLine => {
		const number = index + 1;
		return {
			id: `row-${number}`,
			date: `2026-12-${String((number % 28) + 1).padStart(2, '0')}`,
			reference: `Statement row ${number}`,
			amount: (10 + number * 3).toFixed(2),
			currency: 'EUR'
		};
	});
	const longEntries = longLines.slice(0, 40).map(
		(line): LedgerEntry => ({ ...line, id: `expense-${line.id}`, reference: `Expense for row ${line.id.slice(4)}` })
	);

	let matches = $state<Match[]>([]);
	let longMatches = $state<Match[]>([]);
	let created = $state('');
</script>

<div class="space-y-8">
	<section aria-labelledby="demo-ready" class="space-y-3">
		<h2 id="demo-ready" class="text-base font-semibold">Ready</h2>
		<ReconciliationMatcher
			{lines}
			{entries}
			bind:matches
			{labels}
			moneyPattern="code-and-the-currency-s-own-decimals"
			locale={dateLocale}
			onCreate={(line) => (created = line.reference)}
		/>
		{#if created !== ''}
			<p class="text-sm">{created} create pressed.</p>
		{/if}
	</section>

	<section aria-labelledby="demo-sixty" class="space-y-3">
		<h2 id="demo-sixty" class="text-base font-semibold">Sixty lines</h2>
		<ReconciliationMatcher
			lines={longLines}
			entries={longEntries}
			bind:matches={longMatches}
			{labels}
			moneyPattern="code-and-the-currency-s-own-decimals"
			locale={dateLocale}
		/>
	</section>

	<section aria-labelledby="demo-no-lines" class="space-y-3">
		<h2 id="demo-no-lines" class="text-base font-semibold">No lines</h2>
		<ReconciliationMatcher lines={[]} entries={[]} {labels} moneyPattern="code-and-the-currency-s-own-decimals" locale={dateLocale} />
	</section>

	<section aria-labelledby="demo-loading" class="space-y-3">
		<h2 id="demo-loading" class="text-base font-semibold">Loading</h2>
		<ReconciliationMatcher lines={[]} entries={[]} state="loading" {labels} moneyPattern="code-and-the-currency-s-own-decimals" locale={dateLocale} />
	</section>

	<section aria-labelledby="demo-error" class="space-y-3">
		<h2 id="demo-error" class="text-base font-semibold">Error</h2>
		<ReconciliationMatcher lines={[]} entries={[]} state="error" {labels} moneyPattern="code-and-the-currency-s-own-decimals" locale={dateLocale} />
	</section>
</div>
