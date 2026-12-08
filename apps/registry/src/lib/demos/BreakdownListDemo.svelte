<script lang="ts">
	import BreakdownList from '#blocks/BreakdownList.svelte';
	import type { BreakdownListItem } from '#blocks/BreakdownList.svelte';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const items: BreakdownListItem[] = $derived(
		stress
			? [
					{ id: 'travel', label: 'Travel and accommodation for client visits', amountText: formatAmountText(locale, 12400.5), sharePercent: 28, priorText: formatAmountText(locale, 11200), delta: { text: '+10.7%', tone: 'caution' }, href: '#demo' },
					{ id: 'software', label: 'Software subscriptions', amountText: formatAmountText(locale, 8900), sharePercent: 20, priorText: formatAmountText(locale, 8600), delta: { text: '+3.5%', tone: 'caution' }, href: '#demo' },
					{ id: 'services', label: 'Contracted services', amountText: formatAmountText(locale, 7600), sharePercent: 17, priorText: formatAmountText(locale, 8100), delta: { text: '-6.2%', tone: 'positive' }, href: '#demo' },
					{ id: 'events', label: 'Events and catering', amountText: formatAmountText(locale, 5400), sharePercent: 12, href: '#demo' },
					{ id: 'supplies', label: 'Office supplies', amountText: formatAmountText(locale, 3600), sharePercent: 8, href: '#demo' },
					{ id: 'equipment', label: 'Equipment', amountText: formatAmountText(locale, 3200), sharePercent: 7, href: '#demo' },
					{ id: 'training', label: 'Training', amountText: formatAmountText(locale, 2100), sharePercent: 5, href: '#demo' },
					{ id: 'other', label: 'Other', amountText: formatAmountText(locale, 1300), sharePercent: 3, href: '#demo' }
				]
			: [
					{ id: 'travel', label: 'Travel', amountText: formatAmountText(locale, 1240.5), sharePercent: 38, priorText: formatAmountText(locale, 1120), delta: { text: '+10.7%', tone: 'caution' }, href: '#demo' },
					{ id: 'software', label: 'Software', amountText: formatAmountText(locale, 980), sharePercent: 30, href: '#demo' },
					{ id: 'services', label: 'Services', amountText: formatAmountText(locale, 640), sharePercent: 20, priorText: formatAmountText(locale, 700), delta: { text: '-8.6%', tone: 'positive' }, href: '#demo' },
					{ id: 'supplies', label: 'Supplies', amountText: formatAmountText(locale, 400), sharePercent: 12, href: '#demo' }
				]
	);
</script>

<BreakdownList
	title="Spending by category"
	subtitle="This quarter"
	variant={stress ? 'variance' : 'bars'}
	{items}
/>
