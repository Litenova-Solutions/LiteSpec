<script lang="ts" module>
	export interface RichListPaginationProps {
		pageIndex: number;
		pageSize: number;
		totalCount: number;
		pageSizeOptions?: readonly number[] | undefined;
		onPageChange: (pageIndex: number) => void;
		onPageSizeChange?: ((pageSize: number) => void) | undefined;
		showingLabel?: string | undefined;
		previousLabel?: string | undefined;
		nextLabel?: string | undefined;
		firstLabel?: string | undefined;
		lastLabel?: string | undefined;
		rowsPerPageLabel?: string | undefined;
		pageLabel?: string | undefined;
	}
</script>

<script lang="ts">
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import MetricStrip from './MetricStrip.svelte';
	import type { MetricStripItem } from './MetricStrip.svelte';
	import PaginationBar from './PaginationBar.svelte';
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
		metricsItems = undefined,
		metricsDensity = 'kpi',
		metricsVariant = undefined,
		metricsColumns = undefined,
		tabs = undefined,
		toolbar = undefined,
		footer = undefined,
		pagination = undefined,
		detailDrawer = undefined,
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
		metricsItems?: readonly MetricStripItem[] | undefined;
		metricsDensity?: 'kpi' | 'meta' | undefined;
		metricsVariant?: 'strip' | 'cards' | undefined;
		metricsColumns?: 'auto' | 2 | 3 | 4 | undefined;
		tabs?: Snippet | undefined;
		toolbar?: Snippet | undefined;
		footer?: Snippet | undefined;
		pagination?: RichListPaginationProps | undefined;
		detailDrawer?: Snippet | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();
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
		<div class="min-w-0 space-y-6">
			{#if metricsItems !== undefined && metricsItems.length > 0}
				<MetricStrip
					items={metricsItems}
					density={metricsDensity}
					variant={metricsVariant}
					columns={metricsColumns}
				/>
			{/if}
			<!-- Tabs render here, after the metrics row, not through the PageFrame tabs slot. -->
			{#if tabs !== undefined}
				<div class="min-w-0">
					{@render tabs()}
				</div>
			{/if}
			{#if toolbar !== undefined}
				<div class="min-w-0">
					{@render toolbar()}
				</div>
			{/if}
			{#if children !== undefined}
				<div class="min-w-0">
					{@render children()}
				</div>
			{/if}
			{#if footer !== undefined}
				<div class="min-w-0">
					{@render footer()}
				</div>
			{/if}
			{#if pagination !== undefined}
				<PaginationBar
					pageIndex={pagination.pageIndex}
					pageSize={pagination.pageSize}
					totalCount={pagination.totalCount}
					pageSizeOptions={pagination.pageSizeOptions}
					onPageChange={pagination.onPageChange}
					onPageSizeChange={pagination.onPageSizeChange}
					showingLabel={pagination.showingLabel}
					previousLabel={pagination.previousLabel}
					nextLabel={pagination.nextLabel}
					firstLabel={pagination.firstLabel}
					lastLabel={pagination.lastLabel}
					rowsPerPageLabel={pagination.rowsPerPageLabel}
					pageLabel={pagination.pageLabel}
				/>
			{/if}
		</div>
	</PageFrame>
	{#if detailDrawer !== undefined}
		{@render detailDrawer()}
	{/if}
</div>
