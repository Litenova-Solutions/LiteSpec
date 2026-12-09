<script lang="ts">
	import BreakdownList from '#blocks/BreakdownList.svelte';
	import type { BreakdownListItem } from '#blocks/BreakdownList.svelte';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	// Stress only adds items and lengthens labels. The variant stays bars
	// in both modes; the stacked variant is shown below with the normal
	// item set so the two presentations are never confounded.
	const items: BreakdownListItem[] = $derived(
		stress
			? [
					{ id: 'travel', label: 'Travel and accommodation for client visits', amountText: formatAmountText(locale, 12400.5), sharePercent: 28, priorText: formatAmountText(locale, 11200), delta: { text: '+10.7%', tone: 'caution' } },
					{ id: 'software', label: 'Software subscriptions', amountText: formatAmountText(locale, 8900), sharePercent: 20, priorText: formatAmountText(locale, 8600), delta: { text: '+3.5%', tone: 'caution' } },
					{ id: 'services', label: 'Contracted services', amountText: formatAmountText(locale, 7600), sharePercent: 17, priorText: formatAmountText(locale, 8100), delta: { text: '-6.2%', tone: 'positive' } },
					{ id: 'events', label: 'Events and catering', amountText: formatAmountText(locale, 5400), sharePercent: 12 },
					{ id: 'supplies', label: 'Office supplies', amountText: formatAmountText(locale, 3600), sharePercent: 8 },
					{ id: 'equipment', label: 'Equipment', amountText: formatAmountText(locale, 3200), sharePercent: 7 },
					{ id: 'training', label: 'Training', amountText: formatAmountText(locale, 2100), sharePercent: 5 },
					{ id: 'other', label: 'Other', amountText: formatAmountText(locale, 1300), sharePercent: 3 }
				]
			: [
					{ id: 'travel', label: 'Travel', amountText: formatAmountText(locale, 1240.5), sharePercent: 38, priorText: formatAmountText(locale, 1120), delta: { text: '+10.7%', tone: 'caution' } },
					{ id: 'software', label: 'Software', amountText: formatAmountText(locale, 980), sharePercent: 30 },
					{ id: 'services', label: 'Services', amountText: formatAmountText(locale, 640), sharePercent: 20, priorText: formatAmountText(locale, 700), delta: { text: '-8.6%', tone: 'positive' } },
					{ id: 'supplies', label: 'Supplies', amountText: formatAmountText(locale, 400), sharePercent: 12 }
				]
	);

	const stackedItems: BreakdownListItem[] = $derived([
		{ id: 'travel', label: 'Travel', amountText: formatAmountText(locale, 1240.5), sharePercent: 38 },
		{ id: 'software', label: 'Software', amountText: formatAmountText(locale, 980), sharePercent: 30 },
		{ id: 'services', label: 'Services', amountText: formatAmountText(locale, 640), sharePercent: 20 },
		{ id: 'supplies', label: 'Supplies', amountText: formatAmountText(locale, 400), sharePercent: 12 }
	]);
</script>

<div class="space-y-6">
	<BreakdownList title="Spending by category" subtitle="This quarter" variant="bars" headingLevel={3} {items} />
	<BreakdownList title="Share of spending" subtitle="Stacked variant, same items" variant="stacked" headingLevel={3} items={stackedItems} />
</div>
