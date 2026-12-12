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
		actions = undefined,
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
		factsLabel = 'Details',
		facts = undefined,
		documentBody = undefined,
		activityLabel = 'Activity',
		activity = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string | undefined;
		backHref?: string | undefined;
		backLabel?: string | undefined;
		state?: PageFrameState | undefined;
		actions?: Snippet | undefined;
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
		factsLabel?: string | undefined;
		facts?: Snippet | undefined;
		documentBody?: Snippet | undefined;
		activityLabel?: string | undefined;
		activity?: Snippet | undefined;
		class?: string | undefined;
	} = $props();
</script>

{#snippet statusBadge()}
	{#if status !== undefined}
		<StatusBadge label={status.label} tone={status.tone ?? 'neutral'} />
	{/if}
{/snippet}

<div class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		{title}
		{description}
		{backHref}
		{backLabel}
		{state}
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
		<div
			class={cn(
				'grid min-w-0 items-start gap-6',
				facts !== undefined && '@lg:grid-cols-[minmax(0,1fr)_20rem]'
			)}
		>
			{#if facts !== undefined}
				<aside
					aria-label={factsLabel}
					data-region="facts"
					class="min-w-0 @lg:sticky @lg:top-16 @lg:col-start-2 @lg:row-start-1"
				>
					{@render facts()}
				</aside>
			{/if}
			<div class="flex min-w-0 flex-col gap-6 @lg:col-start-1 @lg:row-start-1">
				{#if documentBody !== undefined}
					<div data-region="document" class="min-w-0">
						{@render documentBody()}
					</div>
				{/if}
				{#if activity !== undefined}
					<section aria-label={activityLabel} data-region="activity" class="min-w-0">
						{@render activity()}
					</section>
				{/if}
			</div>
		</div>
	</PageFrame>
</div>
