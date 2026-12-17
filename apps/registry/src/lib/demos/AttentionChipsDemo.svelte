<script lang="ts">
	import AttentionChips from '#blocks/AttentionChips.svelte';
	import type { AttentionChipItem } from '#blocks/AttentionChips.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let status = $state('');

	const items: AttentionChipItem[] = $derived(
		stress
			? [
					{ id: 'syncs', label: 'Failed synchronisations that need a retry', countText: formatCountText(locale, 1204), href: '#demo-syncs', tone: 'destructive' },
					{ id: 'approvals', label: 'Pending approvals', countText: formatCountText(locale, 12), href: '#demo-approvals', tone: 'caution' },
					{ id: 'mentions', label: 'New mentions', countText: formatCountText(locale, 5), href: '#demo-mentions', tone: 'info' },
					{ id: 'invites', label: 'Open invitations', countText: formatCountText(locale, 3), href: '#demo-invites', tone: 'neutral' }
				]
			: [
					{ id: 'syncs', label: 'Failed syncs', countText: formatCountText(locale, 3), href: '#demo-syncs', tone: 'destructive' },
					{ id: 'approvals', label: 'Pending approvals', countText: formatCountText(locale, 12), href: '#demo-approvals', tone: 'caution' },
					{ id: 'mentions', label: 'New mentions', countText: formatCountText(locale, 5), href: '#demo-mentions', tone: 'info' }
				]
	);

	const selectItems: AttentionChipItem[] = $derived([
		{
			id: 'drafts',
			label: 'Draft expenses',
			countText: formatCountText(locale, 2),
			tone: 'neutral',
			onSelect: () => (status = 'Opened the draft expenses from the chip button.')
		},
		{
			id: 'receipts',
			label: 'Missing receipts',
			countText: formatCountText(locale, 4),
			tone: 'caution',
			onSelect: () => (status = 'Opened the expenses with missing receipts from the chip button.')
		},
		{ id: 'policy', label: 'Policy updates', tone: 'info' }
	]);
</script>

<div class="space-y-6">
	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Chips that link to their list</h3>
		<AttentionChips
			{items}
			action={{ label: 'View all', href: '#demo-all' }}
		/>
		<div id="demo-all" class="scroll-mt-4 space-y-2 text-sm">
			<p class="font-medium">All attention items</p>
			<p class="text-muted-foreground">Every item that needs attention is listed at this address.</p>
		</div>
		<div class="space-y-2 text-sm">
			<p id="demo-syncs" class="scroll-mt-4">
				<span class="font-medium text-foreground">Failed syncs.</span>
				<span class="text-muted-foreground">Synchronisations that need a retry.</span>
			</p>
			<p id="demo-approvals" class="scroll-mt-4">
				<span class="font-medium text-foreground">Pending approvals.</span>
				<span class="text-muted-foreground">Items waiting for a decision.</span>
			</p>
			<p id="demo-mentions" class="scroll-mt-4">
				<span class="font-medium text-foreground">New mentions.</span>
				<span class="text-muted-foreground">Places where you were mentioned.</span>
			</p>
			{#if stress}
				<p id="demo-invites" class="scroll-mt-4">
					<span class="font-medium text-foreground">Open invitations.</span>
					<span class="text-muted-foreground">Invitations not yet answered.</span>
				</p>
			{/if}
		</div>
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Chips with a select handler</h3>
		<AttentionChips
			items={selectItems}
			action={{
				label: 'View all',
				onSelect: () => (status = `All ${formatCountText(locale, selectItems.length)} attention groups shown.`)
			}}
		/>
		{#if status !== ''}
			<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
		{/if}
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Action only</h3>
		<AttentionChips items={[]} action={{ label: 'View all', href: '#demo-all' }} />
	</section>
</div>
