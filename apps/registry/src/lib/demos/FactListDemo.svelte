<script lang="ts">
	import FactList, { type FactListItem } from '#blocks/FactList.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let changed = $state('');

	// One fact of every column kind, a missing value, a change link that leaves the page and one that stays on it.
	const facts = $derived<FactListItem[]>([
		{
			name: 'amount',
			kind: 'money',
			label: stress ? 'Amount claimed for the travel, meals and lodging of the whole trip' : 'Amount',
			value: { amount: '48.90', currency: 'EUR' },
			changeHref: '#amount',
			changeLabel: 'Change amount'
		},
		{ name: 'quantity', kind: 'quantity', label: 'Items', value: '3' },
		{ name: 'dueDate', kind: 'date', label: 'Due date', value: '2026-12-20' },
		{ name: 'submittedAt', kind: 'date-time', label: 'Submitted', value: '2026-12-10T09:30:00+01:00' },
		{ name: 'state', kind: 'status', label: 'State', value: 'approved' },
		{
			name: 'owner',
			kind: 'id',
			label: 'Owner',
			value: 'Ava Brandt',
			changeLabel: 'Change owner',
			onChange: () => (changed = 'Owner')
		},
		{ name: 'note', kind: 'text', label: 'Note', value: null }
	]);
</script>

<div class="space-y-3">
	<FactList
		{facts}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		choices={{ state: { draft: 'Draft', approved: 'Approved' } }}
		tones={{ state: { draft: 'neutral', approved: 'positive' } }}
	/>
	{#if changed !== ''}
		<p class="text-sm" aria-live="polite">{changed} change pressed.</p>
	{/if}
</div>
