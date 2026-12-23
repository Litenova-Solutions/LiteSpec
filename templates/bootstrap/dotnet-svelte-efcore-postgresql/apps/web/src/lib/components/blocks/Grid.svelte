<script lang="ts">
	import { cn } from '#lib/utils.js';
	import { gapClass, gridMinClass, type GapRole, type GridMin } from './layout-roles.js';
	import type { Snippet } from 'svelte';

	let {
		min = 'md',
		gap = 'group',
		class: className,
		children
	}: {
		min?: GridMin;
		gap?: GapRole;
		class?: string;
		children?: Snippet;
	} = $props();
</script>

<div data-region="grid" class={cn('@container grid w-full min-w-0', gridMinClass[min], gapClass[gap], className)}>
	{@render children?.()}
</div>
