<script lang="ts">
	import QueueList from '#blocks/QueueList.svelte';
	import type { QueueListSection } from '#blocks/QueueList.svelte';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let activeSectionId = $state('review');

	const sections: QueueListSection[] = $derived([
		{
			id: 'review',
			label: 'Needs review',
			countText: formatCountText(locale, stress ? 6 : 3),
			items: stress
				? [
						{ id: 'q1', kindLabel: 'Report', title: 'Quarterly report with a very long title that needs wrapping', subtitle: 'Finance', amountText: formatAmountText(locale, 1240.5), status: { label: 'Pending', tone: 'caution' }, href: '#demo', actions: [{ label: 'Open', href: '#demo' }] },
						{ id: 'q2', kindLabel: 'Request', title: 'Budget request for new equipment', subtitle: 'Operations', amountText: formatAmountText(locale, 1899.99), status: { label: 'Pending', tone: 'caution' }, href: '#demo' },
						{ id: 'q3', kindLabel: 'Document', title: 'Contract draft', subtitle: 'Legal', status: { label: 'Waiting', tone: 'info' }, href: '#demo' }
					]
				: [
						{ id: 'q1', kindLabel: 'Report', title: 'Quarterly report', subtitle: 'Finance', amountText: formatAmountText(locale, 1240.5), status: { label: 'Pending', tone: 'caution' }, href: '#demo', actions: [{ label: 'Open', href: '#demo' }] },
						{ id: 'q2', kindLabel: 'Request', title: 'Budget request', subtitle: 'Operations', amountText: formatAmountText(locale, 860), status: { label: 'Pending', tone: 'caution' }, href: '#demo' },
						{ id: 'q3', kindLabel: 'Document', title: 'Contract draft', subtitle: 'Legal', status: { label: 'Waiting', tone: 'info' }, href: '#demo' }
					]
		},
		{
			id: 'done',
			label: 'Completed',
			countText: formatCountText(locale, 15),
			items: [
				{ id: 'd1', kindLabel: 'Report', title: 'Monthly summary', subtitle: 'Finance', status: { label: 'Approved', tone: 'positive' }, href: '#demo' },
				{ id: 'd2', kindLabel: 'Request', title: 'Travel reimbursement', subtitle: 'Operations', amountText: formatAmountText(locale, 612.4), status: { label: 'Approved', tone: 'positive' }, href: '#demo' }
			]
		},
		...(stress
			? [
					{
						id: 'failed',
						label: 'Failed to load',
						items: [],
						error: 'This section could not be loaded.',
						onRetry: () => {},
						retryLabel: 'Try again'
					} satisfies QueueListSection
				]
			: [])
	]);
</script>

<QueueList title="Work queue" headingLevel={3} {sections} layout="tabbed" bind:activeSectionId />
