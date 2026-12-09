<script lang="ts">
	import InboxIcon from '@lucide/svelte/icons/inbox';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	type EmptyStateDensity = 'compact' | 'default' | 'page';

	const densityClass: Record<EmptyStateDensity, string> = {
		compact: 'py-6 px-4',
		default: 'py-10 px-6',
		page: 'py-14 px-6'
	};

	let {
		title,
		description = undefined,
		density = 'default',
		bordered = true,
		icon = undefined,
		actions = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string;
		density?: EmptyStateDensity;
		bordered?: boolean;
		icon?: Snippet;
		actions?: Snippet;
		class?: string;
	} = $props();
</script>

<div class={cn('@container', className)}>
	<div
		class={cn(
			'flex min-w-0 flex-col items-center justify-center text-center',
			densityClass[density],
			bordered && 'rounded-xl border border-dashed border-border'
		)}
	>
		<span
			class="flex size-10 shrink-0 items-center justify-center rounded-lg border border-border bg-muted/40 text-muted-foreground [&>svg]:size-5"
		>
			{#if icon !== undefined}
				{@render icon()}
			{:else}
				<InboxIcon class="size-5" aria-hidden="true" />
			{/if}
		</span>
		<p class="mt-3 max-w-md text-sm font-semibold break-words">{title}</p>
		{#if description !== undefined && description !== ''}
			<p class="mt-1 max-w-md text-sm text-muted-foreground break-words">{description}</p>
		{/if}
		{#if actions !== undefined}
			<div class="mt-4 flex max-w-full flex-wrap items-center justify-center gap-2">
				{@render actions()}
			</div>
		{/if}
	</div>
</div>
