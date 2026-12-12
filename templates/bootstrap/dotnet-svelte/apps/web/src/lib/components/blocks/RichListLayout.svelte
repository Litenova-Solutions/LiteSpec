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
	import { showsPager } from './layout-list-detail-helpers.js';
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
		tabs = undefined,
		toolbar = undefined,
		results = undefined,
		bulkBar = undefined,
		pagination = undefined,
		detailDrawer = undefined,
		class: className = ''
	}: {
		title: string;
		description?: string | undefined;
		backHref?: string | undefined;
		backLabel?: string | undefined;
		state?: PageFrameState | undefined;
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
		tabs?: Snippet | undefined;
		toolbar?: Snippet | undefined;
		results?: Snippet | undefined;
		bulkBar?: Snippet | undefined;
		pagination?: RichListPaginationProps | undefined;
		detailDrawer?: Snippet | undefined;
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
		<div class="flex min-w-0 flex-col gap-3">
			{#if metricsItems !== undefined && metricsItems.length > 0}
				<MetricStrip items={metricsItems} />
			{/if}
			{#if tabs !== undefined}
				<div class="min-w-0">
					{@render tabs()}
				</div>
			{/if}
			<div class="flex min-w-0 flex-col gap-3">
				{#if toolbar !== undefined}
					<div data-region="toolbar" class="min-w-0">
						{@render toolbar()}
					</div>
				{/if}
				{#if results !== undefined}
					<div data-region="results" class="min-w-0">
						{@render results()}
					</div>
				{/if}
				{#if bulkBar !== undefined}
					<div data-region="bulk-bar" class="min-w-0">
						{@render bulkBar()}
					</div>
				{/if}
			</div>
			{#if pagination !== undefined && showsPager(pagination.totalCount, pagination.pageSize)}
				<div data-region="pager" class="min-w-0">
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
				</div>
			{/if}
		</div>
	</PageFrame>
	{#if detailDrawer !== undefined}
		{@render detailDrawer()}
	{/if}
</div>
