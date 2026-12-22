<script lang="ts" module>
	// Words the funnel draws. The consumer supplies them localized.
	export interface FunnelChartLabels {
		// Text of a rate that has no base, such as a funnel whose first stage is zero.
		noRate: string;
		// The share of the stage before, for example "75% of previous".
		ofPrevious: (rate: string) => string;
		// The share of the first stage, for example "75% of first".
		ofFirst: (rate: string) => string;
		loading: string;
		empty: string;
		errorTitle: string;
		retry: string;
	}
</script>

<script lang="ts">
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import Inbox from '@lucide/svelte/icons/inbox';
	import * as Button from '#lib/components/ui/button/index.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import * as Empty from '#lib/components/ui/empty/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import { hasErrorText } from './chart-helpers.js';
	import { funnelStepsOf, rateText, type FunnelStepInput } from './chart-recipe-helpers.js';

	let {
		title,
		description = undefined,
		steps,
		formatCount = undefined,
		locale = undefined,
		labels,
		loading = false,
		error = null,
		onRetry = undefined,
		class: className = '',
	}: {
		title: string;
		description?: string | undefined;
		// The stages in order, first to last, each with its count.
		steps: readonly FunnelStepInput[];
		formatCount?: ((count: number) => string) | undefined;
		locale?: string | undefined;
		labels: FunnelChartLabels;
		loading?: boolean | undefined;
		// Error text in place of the stages. Null or empty means no error.
		error?: string | null | undefined;
		onRetry?: (() => void) | undefined;
		class?: string | undefined;
	} = $props();

	const hasError = $derived(hasErrorText(error));
	const isEmpty = $derived(steps.length === 0);
	const rows = $derived(isEmpty ? [] : funnelStepsOf(steps));
	const countText = $derived(formatCount ?? ((count: number) => count.toLocaleString(locale)));
</script>

{#snippet frameState()}
	{#if loading}
		<div role="status" class="flex min-h-48 flex-col justify-center gap-2">
			<span class="sr-only">{labels.loading}</span>
			<Skeleton class="h-6 w-full" aria-hidden="true" />
			<Skeleton class="h-6 w-4/5" aria-hidden="true" />
			<Skeleton class="h-6 w-3/5" aria-hidden="true" />
		</div>
	{:else if hasError}
		<div class="flex min-h-48 flex-col justify-center">
			<Empty.Root>
				<Empty.Header>
					<Empty.Media variant="icon">
						<TriangleAlertIcon class="size-4" aria-hidden="true" />
					</Empty.Media>
					<Empty.Title>{labels.errorTitle}</Empty.Title>
					<Empty.Description>{error}</Empty.Description>
				</Empty.Header>
				{#if onRetry !== undefined}
					<Empty.Content>
						<Button.Root variant="outline" size="sm" class="min-h-8" onclick={onRetry}>{labels.retry}</Button.Root>
					</Empty.Content>
				{/if}
			</Empty.Root>
		</div>
	{:else if isEmpty}
		<div class="flex min-h-48 flex-col justify-center">
			<Empty.Root>
				<Empty.Header>
					<Empty.Media variant="icon">
						<Inbox class="size-4" aria-hidden="true" />
					</Empty.Media>
					<Empty.Title>{labels.empty}</Empty.Title>
				</Empty.Header>
			</Empty.Root>
		</div>
	{:else}
		<ol class="grid min-h-48 content-center gap-3">
			{#each rows as row, index (index)}
				<li class="grid gap-1">
					<div class="flex min-w-0 flex-wrap items-baseline justify-between gap-x-3 gap-y-0.5">
						<span class="min-w-0 break-words font-medium">{row.label}</span>
						<span class="shrink-0 tabular-nums">{countText(row.count)}</span>
					</div>
					<div class="h-3 w-full overflow-hidden rounded-sm bg-muted" aria-hidden="true">
						<div class="h-full rounded-sm" style:width="{row.widthPercent}%" style:background-color="var(--chart-1)"></div>
					</div>
					<p class="flex flex-wrap gap-x-3 text-sm text-muted-foreground tabular-nums">
						{#if index > 0}
							<span>{labels.ofPrevious(rateText(row.fromPrevious, labels.noRate))}</span>
						{/if}
						<span>{labels.ofFirst(rateText(row.fromFirst, labels.noRate))}</span>
					</p>
				</li>
			{/each}
		</ol>
	{/if}
{/snippet}

<Card.Root class={cn('@container', className)}>
	<Card.Header>
		<div class="flex min-w-0 flex-col gap-1">
			<Card.Title>{title}</Card.Title>
			{#if description !== undefined}
				<Card.Description>{description}</Card.Description>
			{/if}
		</div>
	</Card.Header>
	<Card.Content aria-busy={loading}>
		{@render frameState()}
	</Card.Content>
</Card.Root>
