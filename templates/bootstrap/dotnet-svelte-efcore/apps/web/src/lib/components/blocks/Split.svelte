<script lang="ts">
	import { cn } from '#lib/utils.js';
	import {
		gapClass,
		splitAsidePlacementClass,
		splitColumnsClass,
		splitMainPlacementClass,
		type AsideSide,
		type AsideWidth,
		type GapRole
	} from './layout-roles.js';
	import type { Snippet } from 'svelte';

	let {
		aside = 'end',
		asideWidth = 'md',
		gap = 'section',
		class: className,
		mainContent,
		asideContent
	}: {
		aside?: AsideSide;
		asideWidth?: AsideWidth;
		gap?: GapRole;
		class?: string;
		mainContent?: Snippet;
		asideContent?: Snippet;
	} = $props();
</script>

<div data-region="split" class={cn('@container w-full min-w-0', className)}>
	<div class={cn('grid w-full min-w-0 grid-cols-1', gapClass[gap], splitColumnsClass(aside, asideWidth))}>
		<div data-region="split-main" class={cn('min-w-0', splitMainPlacementClass[aside])}>
			{@render mainContent?.()}
		</div>
		<div data-region="split-aside" class={cn('min-w-0', splitAsidePlacementClass[aside])}>
			{@render asideContent?.()}
		</div>
	</div>
</div>
