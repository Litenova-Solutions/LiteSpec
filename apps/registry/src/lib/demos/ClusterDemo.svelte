<script lang="ts">
	import Cluster from '#blocks/Cluster.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const chips = $derived(
		stress
			? ['Open', 'Waiting for approval from the finance lead', 'Overdue', 'Needs a receipt', 'Shared with the team', 'Archived']
			: ['Open', 'Overdue', 'Needs a receipt']
	);
	const justifies = ['start', 'center', 'end', 'between'] as const;
</script>

<div class="space-y-6 text-start">
	{#each justifies as justify (justify)}
		<div class="space-y-2">
			<p class="text-meta text-muted-foreground">justify: {justify}</p>
			<Cluster justify={justify} class="rounded-md border p-3">
				<Button size="sm" variant="outline">Filter</Button>
				<Button size="sm" variant="outline">Export</Button>
			</Cluster>
		</div>
	{/each}

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">Wrapping chips, gap: group, as: ul</p>
		<div class="max-w-xs">
			<Cluster as="ul" gap="group">
				{#each chips as chip (chip)}
					<li class="rounded-md border px-2 py-1 text-meta">{chip}</li>
				{/each}
			</Cluster>
		</div>
	</div>

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">as: nav, Empty child set</p>
		<Cluster as="nav" class="min-h-8 rounded-md border">{#snippet children()}{/snippet}</Cluster>
	</div>
</div>
