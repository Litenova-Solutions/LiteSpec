<script lang="ts">
	import Grid from '#blocks/Grid.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const items = $derived(
		stress
			? ['Open invoices', 'Paid this month', 'Waiting for approval from the finance team, with the full chain of reviewers', 'Average days to pay', 'Disputed', 'Refunded']
			: ['Open invoices', 'Paid this month', 'Average days to pay']
	);
	const mins = ['xs', 'sm', 'md', 'lg'] as const;
</script>

<div class="space-y-6 text-start">
	{#each mins as min (min)}
		<div class="space-y-2">
			<p class="text-meta text-muted-foreground">min: {min}</p>
			<Grid min={min} class="rounded-md border p-3">
				{#each items as item (item)}
					<div class="rounded-md border p-3 text-body">{item}</div>
				{/each}
			</Grid>
		</div>
	{/each}

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">Narrow container, gap: tight</p>
		<div class="max-w-xs">
			<Grid min="md" gap="tight">
				{#each items as item (item)}
					<div class="rounded-md border p-3 text-body">{item}</div>
				{/each}
			</Grid>
		</div>
	</div>

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">Empty child set</p>
		<Grid min="sm" class="min-h-8 rounded-md border">{#snippet children()}{/snippet}</Grid>
	</div>
</div>
