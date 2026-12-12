<script lang="ts">
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import MetricStrip from './MetricStrip.svelte';
	import type { MetricStripItem } from './MetricStrip.svelte';
	import AttentionChips from './AttentionChips.svelte';
	import type { AttentionChipAction, AttentionChipItem } from './AttentionChips.svelte';
	import {
		attentionChipsWithoutLink,
		dashboardHasAttention
	} from './layout-flow-helpers.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		title,
		description = undefined,
		backHref = undefined,
		backLabel = 'Back',
		state = 'ready',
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
		controls = undefined,
		metricsItems = undefined,
		banner = undefined,
		attentionItems = undefined,
		attentionAction = undefined,
		attentionLabel = undefined,
		primary = undefined,
		secondary = undefined,
		queues = undefined,
		children = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string | undefined;
		backHref?: string | undefined;
		backLabel?: string | undefined;
		state?: PageFrameState | undefined;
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
		controls?: Snippet | undefined;
		metricsItems?: readonly MetricStripItem[] | undefined;
		banner?: Snippet | undefined;
		attentionItems?: readonly AttentionChipItem[] | undefined;
		attentionAction?: AttentionChipAction | undefined;
		attentionLabel?: string | undefined;
		primary?: Snippet | undefined;
		secondary?: Snippet | undefined;
		queues?: Snippet | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const hasAttention = $derived(
		dashboardHasAttention(attentionItems?.length ?? 0, attentionAction !== undefined)
	);
	const unlinkedChipIds = $derived(attentionChipsWithoutLink(attentionItems ?? []));

	// A chip that shows a count must link to the list it counts. The check
	// runs when the chips change, the same way PageFrame checks its commands.
	$effect(() => {
		if (unlinkedChipIds.length > 0) {
			throw new Error(
				`DashboardLayout chips show a count and must link to the list they count: ${unlinkedChipIds.join(', ')}.`
			);
		}
	});
</script>

<div class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		{title}
		{description}
		{backHref}
		{backLabel}
		{state}
		{actions}
		{badge}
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
		<div class="space-y-6">
			{#if hasAttention}
				<AttentionChips
					items={attentionItems ?? []}
					action={attentionAction}
					ariaLabel={attentionLabel}
				/>
			{/if}
			{#if controls !== undefined}
				<div class="flex min-w-0 flex-wrap items-center gap-2">
					{@render controls()}
				</div>
			{/if}
			{#if banner !== undefined}
				<div class="min-w-0">
					{@render banner()}
				</div>
			{/if}
			{#if metricsItems !== undefined && metricsItems.length > 0}
				<MetricStrip items={metricsItems} />
			{/if}
			{#if queues !== undefined}
				<div class="min-w-0">
					{@render queues()}
				</div>
			{/if}
			{#if primary !== undefined && secondary !== undefined}
				<!-- Both cards share one row, so they stretch to the same height. -->
				<div class="grid min-w-0 items-stretch gap-6 @2xl:grid-cols-[minmax(0,1.25fr)_minmax(0,1fr)]">
					<div class="h-full min-w-0 [&>*]:h-full">
						{@render primary()}
					</div>
					<div class="h-full min-w-0 [&>*]:h-full">
						{@render secondary()}
					</div>
				</div>
			{:else if primary !== undefined}
				<div class="min-w-0">
					{@render primary()}
				</div>
			{:else if secondary !== undefined}
				<div class="min-w-0">
					{@render secondary()}
				</div>
			{/if}
			{#if children !== undefined}
				<div class="min-w-0">
					{@render children()}
				</div>
			{/if}
		</div>
	</PageFrame>
</div>
