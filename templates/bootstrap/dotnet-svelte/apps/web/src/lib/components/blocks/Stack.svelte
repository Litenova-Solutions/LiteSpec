<script lang="ts">
	import { cn } from '#lib/utils.js';
	import { gapClass, type GapRole } from './layout-roles.js';
	import type { Snippet } from 'svelte';

	let {
		gap = 'group',
		as = 'div',
		class: className,
		children
	}: {
		gap?: GapRole;
		as?: 'div' | 'ul' | 'ol';
		class?: string;
		children?: Snippet;
	} = $props();
</script>

<svelte:element this={as} data-region="stack" class={cn('flex min-w-0 flex-col', gapClass[gap], className)}>
	{@render children?.()}
</svelte:element>
