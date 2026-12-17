<script lang="ts">
	import FunnelChart, { type FunnelChartLabels } from '#blocks/FunnelChart.svelte';
	import type { FunnelStepInput } from '#blocks/chart-recipe-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');

	const labels = $derived<FunnelChartLabels>(
		nl
			? {
					noRate: 'Geen percentage',
					ofPrevious: (rate: string) => `${rate} van de vorige fase`,
					ofFirst: (rate: string) => `${rate} van de eerste fase`,
					loading: 'Trechter laden',
					empty: 'Nog geen indieningen',
					errorTitle: 'Trechter laden mislukt',
					retry: 'Opnieuw proberen'
				}
			: {
					noRate: 'No rate',
					ofPrevious: (rate: string) => `${rate} of previous`,
					ofFirst: (rate: string) => `${rate} of first`,
					loading: 'Loading the funnel',
					empty: 'No submissions yet',
					errorTitle: 'The funnel did not load',
					retry: 'Try again'
				}
	);

	// The expense approval funnel of one quarter: a stage with a whole rate, one at a hundred percent and one at zero.
	const approval: FunnelStepInput[] = $derived(
		nl
			? [
					{ label: 'Ingediend', count: 40 },
					{ label: 'Met bon', count: 30 },
					{ label: 'Goedgekeurd', count: 20 },
					{ label: 'Terugbetaald', count: 0 }
				]
			: [
					{ label: 'Submitted', count: 40 },
					{ label: 'With receipt', count: 30 },
					{ label: 'Approved', count: 20 },
					{ label: 'Reimbursed', count: 0 }
				]
	);

	const full: FunnelStepInput[] = [
		{ label: 'Submitted', count: 12 },
		{ label: 'With receipt', count: 12 },
		{ label: 'Approved', count: 9 },
		{ label: 'Reimbursed', count: 9 }
	];

	const zeroFirst: FunnelStepInput[] = [
		{ label: 'Submitted', count: 0 },
		{ label: 'Approved', count: 0 }
	];

	// Long stage names and large counts, for the stress case.
	const long: FunnelStepInput[] = [
		{ label: 'Submitted with a receipt and a full description of the travel, meals and lodging for the trip', count: 12480 },
		{ label: 'Checked by the approver against the policy limits for the trip and its line items', count: 9913 },
		{ label: 'Approved for payment in the monthly run', count: 8102 }
	];
</script>

<div class="space-y-6">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Met een nulfase en een fase van honderd procent' : 'With a zero stage and a stage at one hundred percent'}
		</p>
		<FunnelChart
			title={nl ? 'Goedkeuring van declaraties' : 'Expense approval'}
			description={nl ? 'Aantal declaraties per fase in het kwartaal.' : 'Number of expense claims per stage in the quarter.'}
			steps={approval}
			{locale}
			{labels}
		/>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Een fase die alles houdt, en een fase die de helft verliest' : 'A stage that keeps every record, and a stage that loses half'}
		</p>
		<FunnelChart title={nl ? 'Volledige trechter' : 'Full funnel'} steps={full} {locale} {labels} />
	</div>

	{#if stress}
		<div class="space-y-2">
			<p class="text-xs font-medium text-muted-foreground">Long stage names and large counts</p>
			<FunnelChart
				title="Approval of the travel claims for the whole sales team across every region this quarter"
				description="Long names wrap in place, and each count keeps its digits on one line."
				steps={long}
				{locale}
				{labels}
			/>
		</div>
	{/if}

	<div class="grid gap-4 @container">
		<div class="grid gap-4 @lg:grid-cols-3">
			<FunnelChart title={nl ? 'Nulfase' : 'Zero first stage'} steps={zeroFirst} {locale} {labels} />
			<FunnelChart title={nl ? 'Laden' : 'Loading example'} steps={[]} {locale} {labels} loading />
			<FunnelChart
				title={nl ? 'Fout' : 'Error example'}
				steps={approval}
				{locale}
				{labels}
				error={nl ? 'De trechter is nu niet beschikbaar.' : 'The funnel is unavailable right now.'}
			/>
		</div>
	</div>
</div>
