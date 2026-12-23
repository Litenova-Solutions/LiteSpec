<script lang="ts">
	import { cn } from '#lib/utils.js';
	import { gapClass, justifyClass, type GapRole, type JustifyRole } from './layout-roles.js';
	import type { Snippet } from 'svelte';

	let {
		gap = 'tight',
		justify = 'start',
		as = 'div',
		class: className,
		children
	}: {
		gap?: GapRole;
		justify?: JustifyRole;
		as?: 'div' | 'ul' | 'ol' | 'nav';
		class?: string;
		children?: Snippet;
	} = $props();
</script>

<svelte:element
	this={as}
	data-region="cluster"
	class={cn('flex min-w-0 flex-wrap items-center', gapClass[gap], justifyClass[justify], className)}
>
	{@render children?.()}
</svelte:element>
