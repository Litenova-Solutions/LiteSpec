<script lang="ts">
	import Sparkline, { type SparklineLabels } from '#blocks/Sparkline.svelte';
	import type { TrendWord } from '#blocks/chart-recipe-helpers.js';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');
	const trendWords: Record<TrendWord, string> = $derived(
		nl ? { up: 'stijgend', down: 'dalend', flat: 'vlak' } : { up: 'rising', down: 'falling', flat: 'flat' }
	);

	const labels = $derived<SparklineLabels>(
		nl
			? {
					summary: (first: string, last: string, trend: TrendWord) =>
						`Eerste ${first}, laatste ${last}, ${trendWords[trend]}`,
					loading: 'Trend laden',
					empty: 'Geen gegevens'
				}
			: {
					summary: (first: string, last: string, trend: TrendWord) =>
						`First ${first}, last ${last}, ${trendWords[trend]}`,
					loading: 'Loading the trend',
					empty: 'No data'
				}
	);

	const count = (value: number) => formatCountText(locale, value);

	const rows = $derived<{ label: string; values: number[] }[]>([
		{ label: nl ? 'Stijgend' : 'Rising', values: [12, 14, 15, 19, 22, 26] },
		{ label: nl ? 'Dalend' : 'Falling', values: [40, 36, 31, 27, 20, 18] },
		{ label: nl ? 'Vlak' : 'Flat', values: [9, 11, 9, 10, 9, 9] },
		{ label: nl ? 'Constant' : 'Constant', values: [5, 5, 5, 5] },
		{ label: nl ? 'Een punt' : 'One point', values: [7] },
		{ label: nl ? 'Leeg' : 'Empty', values: [] }
	]);

	const longLabel = $derived(nl
		? 'Gemiddelde van het aantal declaraties per regio over de laatste twaalf maanden van het kwartaal'
		: 'Average claims per region over the last twelve months of the quarter, across every office');
</script>

<div class="space-y-6">
	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'In een tabelcel, naast de laatste waarde' : 'In a table cell, beside the last value'}
		</p>
		<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
		<div class="overflow-x-auto overflow-y-hidden" role="region" tabindex="0" aria-label={nl ? 'Trend per categorie' : 'Trend per category'}>
			<table class="w-full caption-bottom text-sm">
				<thead>
					<tr class="border-b">
						<th class="h-10 px-2 text-start font-medium">{nl ? 'Categorie' : 'Category'}</th>
						<th class="h-10 px-2 text-start font-medium">{nl ? 'Zes maanden' : 'Six months'}</th>
					</tr>
				</thead>
				<tbody>
					{#each rows as row (row.label)}
						<tr class="border-b">
							<td class="p-2">{row.label}</td>
							<td class="p-2">
								<Sparkline values={row.values} formatValue={count} {labels} />
							</td>
						</tr>
					{/each}
					{#if stress}
						<tr class="border-b">
							<td class="p-2 break-words">{longLabel}</td>
							<td class="p-2">
								<Sparkline values={[3, 8, 2, 9, 4, 7, 5, 11, 6, 10, 8, 12]} formatValue={count} {labels} />
							</td>
						</tr>
					{/if}
				</tbody>
			</table>
		</div>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Naast een kengetal' : 'Beside a metric figure'}
		</p>
		<div class="flex flex-wrap items-baseline gap-x-4 gap-y-2">
			<span class="text-sm text-muted-foreground">{nl ? 'Declaraties' : 'Claims'}</span>
			<span class="text-2xl font-semibold tabular-nums">{count(26)}</span>
			<Sparkline values={rows[0]?.values ?? []} formatValue={count} {labels} />
		</div>
	</div>

	<div class="space-y-2">
		<p class="text-xs font-medium text-muted-foreground">
			{nl ? 'Laden en fout, in dezelfde ruimte' : 'Loading and error, in the same space'}
		</p>
		<div class="flex flex-wrap items-center gap-4">
			<Sparkline values={[]} formatValue={count} {labels} loading />
			<Sparkline
				values={rows[0]?.values ?? []}
				formatValue={count}
				{labels}
				error={nl ? 'Niet beschikbaar' : 'Unavailable'}
			/>
		</div>
	</div>
</div>
