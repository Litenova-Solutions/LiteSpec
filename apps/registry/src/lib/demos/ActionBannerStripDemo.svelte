<script lang="ts">
	import ActionBannerStrip from '#blocks/ActionBannerStrip.svelte';
	import type { ActionBannerPill } from '#blocks/ActionBannerStrip.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let visible = $state(true);
	let status = $state('');

	// Pill counts stay plain integers here; the block renders them as given.
	const pills: ActionBannerPill[] = $derived(
		stress
			? [
					{
						id: 'blocked',
						label: 'Blocked tasks that need a decision from the workspace owner',
						count: 3,
						tone: 'destructive',
						onSelect: () => (status = 'Opened the blocked tasks from the banner pill.')
					},
					{
						id: 'reviews',
						label: 'Pending reviews',
						count: 12,
						tone: 'caution',
						onSelect: () => (status = 'Opened the pending reviews from the banner pill.')
					},
					{
						id: 'syncs',
						label: 'Failed syncs',
						count: 128,
						tone: 'info',
						onSelect: () => (status = 'Opened the failed syncs from the banner pill.')
					}
				]
			: [
					{
						id: 'blocked',
						label: 'Blocked tasks',
						count: 3,
						tone: 'destructive',
						onSelect: () => (status = 'Opened the blocked tasks from the banner pill.')
					},
					{
						id: 'reviews',
						label: 'Pending reviews',
						count: 12,
						tone: 'caution',
						onSelect: () => (status = 'Opened the pending reviews from the banner pill.')
					}
				]
	);
</script>

<div class="space-y-4">
	{#if visible}
		<ActionBannerStrip
			variant="cta-bar"
			tone="caution"
			title={stress ? 'Quarterly report needs review before it can be sent to the whole workspace' : 'Quarterly report needs review'}
			description={stress
				? 'Three tasks are blocked, twelve items wait for review, and the report deadline is this week.'
				: 'Three tasks are blocked and twelve items wait for review.'}
			{pills}
		>
			{#snippet actions()}
				<Button size="sm" variant="outline" onclick={() => (visible = false)}>Dismiss</Button>
			{/snippet}
		</ActionBannerStrip>
	{:else}
		<div class="flex items-center gap-3">
			<p class="text-sm text-muted-foreground">Banner dismissed.</p>
			<Button variant="outline" size="sm" onclick={() => (visible = true)}>Show banner again</Button>
		</div>
	{/if}

	{#if status !== ''}
		<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
	{/if}

	<ActionBannerStrip
		variant="inline-alert"
		tone="positive"
		title="All syncs completed"
		description={`${formatCountText(locale, 42)} items synced successfully.`}
		pills={[
			{
				id: 'done',
				label: 'View sync log',
				onSelect: () => (status = 'Opened the sync log from the inline alert pill.')
			}
		]}
	/>
</div>
