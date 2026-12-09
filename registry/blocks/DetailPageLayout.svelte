<script lang="ts">
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import type { StatusTone } from './StatusBadge.svelte';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		title,
		description = undefined,
		backHref = undefined,
		backLabel = 'Back',
		state = 'ready',
		width = 'default',
		actions = undefined,
		badge = undefined,
		tabs = undefined,
		emptyTitle = 'Nothing here yet',
		emptyDescription = undefined,
		emptyAction = undefined,
		errorTitle = 'Something went wrong',
		errorMessage = null,
		errorTraceId = null,
		onRetry = undefined,
		retryLabel = 'Try again',
		guardTitle = 'Not available',
		guardDescription = 'This page is not available right now.',
		guardActionHref = undefined,
		guardActionLabel = 'Back to home',
		status = undefined,
		asideLabel = 'Details',
		asideWidth = 'default',
		stickyAside = true,
		aside = undefined,
		footer = undefined,
		children = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string | undefined;
		backHref?: string | undefined;
		backLabel?: string | undefined;
		state?: PageFrameState | undefined;
		width?: 'default' | 'narrow' | 'wide' | undefined;
		actions?: Snippet | undefined;
		badge?: Snippet | undefined;
		tabs?: Snippet | undefined;
		emptyTitle?: string | undefined;
		emptyDescription?: string | undefined;
		emptyAction?: Snippet | undefined;
		errorTitle?: string | undefined;
		errorMessage?: string | null | undefined;
		errorTraceId?: string | null | undefined;
		onRetry?: (() => void) | undefined;
		retryLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		status?: { label: string; tone?: StatusTone | undefined } | undefined;
		asideLabel?: string | undefined;
		asideWidth?: 'default' | 'wide' | undefined;
		stickyAside?: boolean | undefined;
		aside?: Snippet | undefined;
		footer?: Snippet | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

const asideGridClass = $derived(
	asideWidth === 'wide'
		? '@2xl:grid-cols-[minmax(0,1fr)_24rem]'
		: '@2xl:grid-cols-[minmax(0,1fr)_20rem]'
);
const stickyAsideClass = $derived(stickyAside ? '@2xl:sticky @2xl:top-6' : '');
</script>

{#snippet statusBadge()}
	{#if status !== undefined}
		<StatusBadge label={status.label} tone={status.tone ?? 'neutral'} />
	{:else}
		{@render badge?.()}
	{/if}
{/snippet}

<div class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		{title}
		{description}
		{backHref}
		{backLabel}
		{state}
		{width}
		{actions}
		badge={statusBadge}
		{tabs}
		{emptyTitle}
		{emptyDescription}
		{emptyAction}
		{errorTitle}
		{errorMessage}
		{errorTraceId}
		{onRetry}
		{retryLabel}
		{guardTitle}
		{guardDescription}
		{guardActionHref}
		{guardActionLabel}
	>
		{#if aside !== undefined}
			<div
				class={cn(
					'grid items-start gap-6 @lg:grid-cols-[minmax(0,2fr)_minmax(16rem,1fr)]',
					asideGridClass
				)}
			>
				<div class="min-w-0 space-y-4">
					{@render children?.()}
				</div>
				<aside aria-label={asideLabel} class={cn('min-w-0 self-start', stickyAsideClass)}>
					{@render aside()}
				</aside>
			</div>
		{:else}
			<div class="min-w-0 space-y-4">
				{@render children?.()}
			</div>
		{/if}
		{#if footer !== undefined}
			<div class="sticky bottom-0 border-t bg-background/95 py-3 mt-4">
				{@render footer()}
			</div>
		{/if}
	</PageFrame>
</div>
