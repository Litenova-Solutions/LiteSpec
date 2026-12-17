<script lang="ts">
	import Split from '#blocks/Split.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const body = $derived(
		stress
			? 'The main column holds the long description of this record, which keeps going across several lines so the wrap and the stack below the container width are both visible.'
			: 'The main column holds the record.'
	);
	const sides = ['end', 'start'] as const;
	const widths = ['sm', 'md', 'lg'] as const;
</script>

<div class="space-y-6 text-start">
	{#each sides as side (side)}
		{#each widths as width (width)}
			<div class="space-y-2">
				<p class="text-meta text-muted-foreground">aside: {side}, asideWidth: {width}</p>
				<Split aside={side} asideWidth={width} class="rounded-md border p-3">
					{#snippet mainContent()}
						<p class="text-body">{body}</p>
					{/snippet}
					{#snippet asideContent()}
						<p class="text-body">Aside for the record.</p>
					{/snippet}
				</Split>
			</div>
		{/each}
	{/each}

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">Narrow container: the aside stacks below the main column</p>
		<div class="max-w-xs">
			<Split aside="end" asideWidth="lg" gap="tight" class="rounded-md border p-3">
				{#snippet mainContent()}
					<p class="text-body">{body}</p>
				{/snippet}
				{#snippet asideContent()}
					<p class="text-body">Aside below.</p>
				{/snippet}
			</Split>
		</div>
	</div>

	<div class="space-y-2">
		<p class="text-meta text-muted-foreground">Empty main and aside</p>
		<Split class="min-h-8 rounded-md border" />
	</div>
</div>
