<script lang="ts">
	import { gapClass, gridMinClass, headingLevelForDepth, justifyClass, measureClass, splitColumnsClass } from '#blocks/layout-roles.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const depths = $derived(stress ? [0, 1, 2, 5, 6, 9] : [1, 2, 3]);
	const rows = $derived([
		{ name: 'gapClass.tight', value: gapClass.tight },
		{ name: 'justifyClass.between', value: justifyClass.between },
		{ name: 'gridMinClass.md', value: gridMinClass.md },
		{ name: 'splitColumnsClass(end, md)', value: splitColumnsClass('end', 'md') },
		{ name: 'measureClass.form', value: measureClass.form }
	]);
</script>

<div class="space-y-4 text-start">
	<ul class="divide-y overflow-x-auto overflow-y-hidden rounded-lg border">
		{#each rows as row (row.name)}
			<li class="grid gap-tight px-3 py-2">
				<span class="min-w-0 break-all font-mono text-body font-medium">{row.name}</span>
				<span class="min-w-0 break-all font-mono text-meta text-muted-foreground">{row.value}</span>
			</li>
		{/each}
	</ul>
	<ul class="divide-y overflow-x-auto overflow-y-hidden rounded-lg border">
		{#each depths as depth (depth)}
			<li class="flex justify-between gap-tight px-3 py-2 text-body">
				<span>Depth {depth}</span>
				<span class="font-mono">h{headingLevelForDepth(depth)}</span>
			</li>
		{/each}
	</ul>
</div>
