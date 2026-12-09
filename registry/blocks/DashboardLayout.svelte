<script lang="ts">
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import MetricStrip from './MetricStrip.svelte';
	import type { MetricStripItem } from './MetricStrip.svelte';
	import AttentionChips from './AttentionChips.svelte';
	import type { AttentionChipAction, AttentionChipItem } from './AttentionChips.svelte';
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
		controls = undefined,
		metricsItems = undefined,
		metricsDensity = 'kpi',
		metricsVariant = undefined,
		metricsColumns = undefined,
		banner = undefined,
		attentionItems = undefined,
		attentionAction = undefined,
		attentionLabel = undefined,
		primary = undefined,
		secondary = undefined,
		queues = undefined,
		splitRatio = 'weighted',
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
		controls?: Snippet | undefined;
		metricsItems?: readonly MetricStripItem[] | undefined;
		metricsDensity?: 'kpi' | 'meta' | undefined;
		metricsVariant?: 'strip' | 'cards' | undefined;
		metricsColumns?: 'auto' | 2 | 3 | 4 | undefined;
		banner?: Snippet | undefined;
		attentionItems?: readonly AttentionChipItem[] | undefined;
		attentionAction?: AttentionChipAction | undefined;
		attentionLabel?: string | undefined;
		primary?: Snippet | undefined;
		secondary?: Snippet | undefined;
		queues?: Snippet | undefined;
		splitRatio?: 'weighted' | 'equal' | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const hasAttention = $derived(
		(attentionItems !== undefined && attentionItems.length > 0) || attentionAction !== undefined
	);
	const splitClass = $derived(
		splitRatio === 'equal'
			? '@2xl:grid-cols-2'
			: '@2xl:grid-cols-[minmax(0,1.25fr)_minmax(0,1fr)]'
	);
</script>

<div class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		{title}
		{description}
		{backHref}
		{backLabel}
		{state}
		{width}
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
			{#if controls !== undefined}
				<div class="flex min-w-0 flex-wrap items-center gap-2">
					{@render controls()}
				</div>
			{/if}
			{#if metricsItems !== undefined && metricsItems.length > 0}
				<MetricStrip
					items={metricsItems}
					density={metricsDensity}
					variant={metricsVariant}
					columns={metricsColumns}
				/>
			{/if}
			{#if banner !== undefined}
				<div class="min-w-0">
					{@render banner()}
				</div>
			{/if}
			{#if hasAttention}
				<AttentionChips
					items={attentionItems ?? []}
					action={attentionAction}
					ariaLabel={attentionLabel}
				/>
			{/if}
			{#if primary !== undefined && secondary !== undefined}
				<div class={cn('grid min-w-0 gap-6', splitClass)}>
					<div class="min-w-0">
						{@render primary()}
					</div>
					<div class="min-w-0">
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
			{#if queues !== undefined}
				<div class="min-w-0">
					{@render queues()}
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
