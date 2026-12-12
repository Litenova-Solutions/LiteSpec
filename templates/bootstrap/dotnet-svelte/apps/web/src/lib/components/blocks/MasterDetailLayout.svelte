<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import ArrowLeftIcon from '@lucide/svelte/icons/arrow-left';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import type { StatusTone } from './StatusBadge.svelte';
	import { masterDetailPaneState } from './layout-list-detail-helpers.js';

	let {
		title,
		description = undefined,
		backHref = undefined,
		backLabel = 'Back',
		state = 'ready',
		actions = undefined,
		status = undefined,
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
		summary = undefined,
		listLabel,
		detailLabel,
		narrowView = $bindable<'list' | 'detail'>('list'),
		onBackToList = undefined,
		backToListLabel = 'Back to list',
		detailHref = undefined,
		openDetailLabel = 'Open full page',
		emptyDetailText = 'Select an item to see its details.',
		hasDetail = true,
		list = undefined,
		detail = undefined,
		detailFooter = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string | undefined;
		backHref?: string | undefined;
		backLabel?: string | undefined;
		state?: PageFrameState | undefined;
		actions?: Snippet | undefined;
		status?: { label: string; tone?: StatusTone | undefined } | undefined;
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
		summary?: Snippet | undefined;
		listLabel: string;
		detailLabel: string;
		narrowView?: 'list' | 'detail' | undefined;
		onBackToList?: (() => void) | undefined;
		backToListLabel?: string | undefined;
		detailHref?: string | undefined;
		openDetailLabel?: string | undefined;
		emptyDetailText?: string | undefined;
		hasDetail?: boolean | undefined;
		list?: Snippet | undefined;
		detail?: Snippet | undefined;
		detailFooter?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const paneState = $derived(masterDetailPaneState(hasDetail, detail !== undefined));

	function handleBackToList() {
		narrowView = 'list';
		onBackToList?.();
	}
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
		<div class="flex min-w-0 flex-col gap-6">
			{#if summary !== undefined}
				{@render summary()}
			{/if}
			<div
				data-region="panes"
				class={cn(
					'grid min-w-0 items-start gap-6',
					hasDetail && '@lg:grid-cols-[minmax(16rem,5fr)_minmax(0,7fr)]'
				)}
			>
				<section
					aria-label={listLabel}
					class={cn('min-w-0', hasDetail && narrowView === 'detail' && 'hidden @lg:block')}
				>
					{@render list?.()}
				</section>
				{#if paneState !== 'hidden'}
					<section
						aria-label={detailLabel}
						class={cn(
							'flex min-w-0 flex-col gap-6 @lg:sticky @lg:top-16',
							narrowView === 'list' && 'hidden @lg:flex'
						)}
					>
						<div class="flex flex-wrap items-center gap-3">
							<div class="@lg:hidden">
								<Button variant="ghost" size="sm" onclick={handleBackToList}>
									<ArrowLeftIcon class="size-4" aria-hidden="true" />
									{backToListLabel}
								</Button>
							</div>
							{#if paneState === 'selected' && detailHref !== undefined}
								<Button variant="outline" size="sm" href={detailHref}>{openDetailLabel}</Button>
							{/if}
						</div>
						{#if paneState === 'selected'}
							{@render detail?.()}
							{#if detailFooter !== undefined}
								<div data-region="actions" class="min-w-0">
									{@render detailFooter()}
								</div>
							{/if}
						{:else}
							<p class="text-sm text-muted-foreground break-words">{emptyDetailText}</p>
						{/if}
					</section>
				{/if}
			</div>
		</div>
	</PageFrame>
</div>
