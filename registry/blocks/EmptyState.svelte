<script lang="ts" module>
	export type EmptyStateKind = 'first-use' | 'no-results';
	export type EmptyStateDensity = 'compact' | 'default' | 'page';
</script>

<script lang="ts">
	import InboxIcon from '@lucide/svelte/icons/inbox';
	import SearchXIcon from '@lucide/svelte/icons/search-x';
	import type { Snippet } from 'svelte';
	import { cn } from '#lib/utils.js';
	import {
		Empty,
		EmptyContent,
		EmptyDescription,
		EmptyHeader,
		EmptyMedia,
		EmptyTitle
	} from '#lib/components/ui/empty/index.js';

	const densityClass: Record<EmptyStateDensity, string> = {
		compact: 'py-6 px-4',
		default: 'py-10 px-6',
		page: 'py-14 px-6'
	};

	const kindIcon: Record<EmptyStateKind, typeof InboxIcon> = {
		'first-use': InboxIcon,
		'no-results': SearchXIcon
	};

	let {
		title,
		description = undefined,
		kind = 'first-use',
		density = 'default',
		bordered = true,
		icon = undefined,
		actions = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string;
		kind?: EmptyStateKind;
		density?: EmptyStateDensity;
		bordered?: boolean;
		icon?: Snippet;
		actions?: Snippet;
		class?: string;
	} = $props();

	const KindIcon = $derived(kindIcon[kind]);
</script>

<Empty class={cn('min-w-0', densityClass[density], bordered ? 'border' : 'border-0', className)}>
	<EmptyHeader>
		<EmptyMedia variant="icon">
			{#if icon !== undefined}
				{@render icon()}
			{:else}
				<KindIcon aria-hidden="true" />
			{/if}
		</EmptyMedia>
		<EmptyTitle class="break-words">{title}</EmptyTitle>
		{#if description !== undefined && description !== ''}
			<EmptyDescription class="break-words">{description}</EmptyDescription>
		{/if}
	</EmptyHeader>
	{#if actions !== undefined}
		<EmptyContent>
			<div class="flex max-w-full flex-wrap items-center justify-center gap-2">
				{@render actions()}
			</div>
		</EmptyContent>
	{/if}
</Empty>
