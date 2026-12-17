<script lang="ts">
	import ReportPage, { type ReportContract, type ReportPageLabels, type ReportRow } from '#blocks/ReportPage.svelte';
	import Section from '#blocks/Section.svelte';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// Demo data: expenses in USD. One refund is negative, so the red pattern has a value to draw.
	// The amounts add to 177.00 exactly, and the lines to 9.
	const accounts = [
		'Client lunch',
		'Train tickets to the regional office, both directions, with the seat reservation fee',
		'Hotel, two nights',
		'Refund: conference fee',
		'Taxi from the airport',
		'Printer paper'
	];
	const amounts = ['12.50', '40.00', '-3.25', '0.10', '7.65', '120.00'];
	const lines = ['1', '2', '1', '1', '3', '1'];

	const rows = $derived<ReportRow[]>(
		Array.from({ length: stress ? 12 : 6 }, (_, index) => {
			const slot = index % amounts.length;
			return {
				reference: `EXP-${String(1001 + index)}`,
				account: accounts[slot] ?? 'Expense',
				amount: { amount: amounts[slot] ?? '0', currency: 'USD' },
				lines: lines[slot] ?? '1',
				postedAt: `2026-04-${String(10 + index).padStart(2, '0')}T09:00:00+01:00`
			};
		})
	);

	const periodLabels: Record<string, string> = { march: 'March', april: 'April', may: 'May', june: 'June' };

	const parameters: FormField[] = [
		{ name: 'period', kind: 'choice', required: true, choices: ['march', 'april', 'may', 'june'] },
		{ name: 'refunds', kind: 'boolean', required: false }
	];

	const contract: ReportContract = {
		report: {
			parameters,
			columns: [
				{ name: 'reference', kind: 'id' },
				{ name: 'account', kind: 'text' },
				{ name: 'amount', kind: 'money' },
				{ name: 'lines', kind: 'quantity' },
				{ name: 'postedAt', kind: 'date-time' }
			],
			exports: ['use-case/reporting.export-report']
		}
	};

	const labels = $derived<ReportPageLabels>({
		title: stress ? 'Expense report for the complete April reporting period, with every refund' : 'Expense report',
		description: 'A report page: parameters that run on Apply, the results with a totals row, a section for charts, and the exports.',
		columns: { reference: 'Reference', account: 'Account', amount: 'Amount', lines: 'Lines', postedAt: 'Posted' },
		fields: {
			period: {
				label: 'Period',
				hint: 'The month the report covers.',
				choices: periodLabels
			},
			refunds: { label: 'Include refunds' }
		},
		apply: 'Apply',
		applied: (applied: FormValues) => {
			const period = typeof applied.period === 'string' ? (periodLabels[applied.period] ?? applied.period) : '';
			return `Showing ${period}, ${applied.refunds === true ? 'refunds included' : 'refunds left out'}.`;
		},
		resultsTitle: 'Results',
		totals: 'Total',
		zone: (zone) => `Times in ${zone}`,
		exports: { 'use-case/reporting.export-report': 'Export report' },
		retry: 'Try again',
		states: {
			empty: {
				title: 'No expenses in this period',
				description: 'Choose another period to see its expenses.'
			},
			refused: {
				title: 'This period cannot be reported yet',
				description: 'The period is still open. Choose a closed period.'
			},
			error: {
				title: 'The report could not be loaded',
				description: 'Reload the page to try again.'
			},
			forbidden: {
				title: 'Not available',
				description: 'You cannot see this report.'
			}
		}
	});

	const states: readonly TemplateState[] = ['ready', 'loading', 'empty', 'refused', 'error', 'forbidden'];
	let chosen = $state<TemplateState>('ready');
	let values = $state<FormValues>({ period: 'april', refunds: false });
	let runs = $state(0);
	let exported = $state(0);
	let retried = $state(0);

	const commands: TemplateCommand[] = [
		{ id: 'use-case/spending.list-expenses', label: 'Expenses', href: '#expenses' },
		{ id: 'use-case/reporting.archive-report', label: 'Archive report', disabled: true }
	];
</script>

<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
	{#each states as token (token)}
		<Button
			size="sm"
			variant={chosen === token ? 'default' : 'outline'}
			aria-pressed={chosen === token}
			onclick={() => (chosen = token)}>{token}</Button
		>
	{/each}
</div>

<p class="mt-3 text-sm text-muted-foreground">Applied {runs} times. Exported {exported} times. Retried {retried} times.</p>

<div class="mt-3">
	<ReportPage
		{contract}
		entryFormats={{ money: 'money-out-in-red-with-a-true-minus', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		{labels}
		{rows}
		bind:values
		state={chosen}
		{commands}
		onApply={() => (runs += 1)}
		onExport={() => (exported += 1)}
		onRetry={() => (retried += 1)}
	>
		{#snippet sections()}
			<Section title="Largest expenses">
				<ol class="list-decimal ps-5">
					{#each accounts.slice(0, 2) as account (account)}
						<li>{account}</li>
					{/each}
				</ol>
			</Section>
		{/snippet}
	</ReportPage>
</div>
