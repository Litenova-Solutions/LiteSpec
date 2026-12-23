<script lang="ts" module>
	export type ReadinessStepState = 'done' | 'todo' | 'blocked';

	export interface ReadinessStep {
		id: string;
		label: string;
		detail?: string | undefined;
		href?: string | undefined;
		state: ReadinessStepState;
		actionLabel?: string | undefined;
	}
</script>

<script lang="ts">
	import CircleIcon from '@lucide/svelte/icons/circle';
	import { readinessPercent } from './workflow-helpers.js';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import XIcon from '@lucide/svelte/icons/x';
	import * as Button from '#lib/components/ui/button/index.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import { Progress } from '#lib/components/ui/progress/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';

	type StepIcon = typeof CircleIcon;

	const stateConfig: Record<ReadinessStepState, { className: string; icon: StepIcon }> = {
		done: { className: 'text-status-positive-fg', icon: CircleCheckIcon },
		todo: { className: 'text-muted-foreground', icon: CircleIcon },
		blocked: { className: 'text-status-caution-fg', icon: TriangleAlertIcon }
	};

	let {
		title,
		progressLabel,
		completedCount,
		totalCount,
		steps,
		onDismiss = undefined,
		dismissLabel = 'Dismiss',
		loading = false,
		loadingLabel = 'Loading',
		doneLabel = 'Done',
		todoLabel = 'To do',
		blockedLabel = 'Blocked',
		blockingLabel = undefined,
		blockingRemainingLabel = undefined,
		readyLabel = undefined,
		recommendedLabel = undefined,
		emptyText = 'No steps yet.',
		class: className = ''
	}: {
		title: string;
		progressLabel: string;
		completedCount: number;
		totalCount: number;
		steps: readonly ReadinessStep[];
		onDismiss?: (() => void) | undefined;
		dismissLabel?: string | undefined;
		loading?: boolean | undefined;
		loadingLabel?: string | undefined;
		doneLabel?: string | undefined;
		todoLabel?: string | undefined;
		blockedLabel?: string | undefined;
		// State word for a blocked step. Overrides blockedLabel when given.
		blockingLabel?: string | undefined;
		// State word shown while blocked steps remain.
		blockingRemainingLabel?: string | undefined;
		// State word for a done step and for a checklist with nothing left to do. Overrides doneLabel when given.
		readyLabel?: string | undefined;
		// State word shown while steps remain to do and none is blocked.
		recommendedLabel?: string | undefined;
		emptyText?: string | undefined;
		class?: string | undefined;
	} = $props();

	function stateLabel(state: ReadinessStepState): string {
		if (state === 'done') return readyLabel ?? doneLabel;
		if (state === 'blocked') return blockingLabel ?? blockedLabel;
		return todoLabel;
	}

	const percent = $derived(readinessPercent(completedCount, totalCount));
	const blockedCount = $derived(steps.filter((step) => step.state === 'blocked').length);
	const hasStateWords = $derived(
		blockingLabel !== undefined ||
			blockingRemainingLabel !== undefined ||
			readyLabel !== undefined ||
			recommendedLabel !== undefined
	);
	const summaryWord = $derived.by((): string | undefined => {
		if (!hasStateWords) return undefined;
		if (blockedCount > 0) return blockingRemainingLabel ?? blockingLabel ?? blockedLabel;
		if (totalCount > 0 && completedCount >= totalCount) return readyLabel ?? doneLabel;
		if (steps.some((step) => step.state === 'todo')) return recommendedLabel;
		return undefined;
	});
</script>

<Card.Root class={cn('@container', className)} aria-busy={loading}>
	<Card.Header>
		<div class="flex min-w-0 flex-col gap-1">
			<Card.Title>{title}</Card.Title>
			{#if !loading}<Card.Description>{progressLabel}</Card.Description>{/if}
			{#if !loading && summaryWord !== undefined}
				<p class="text-xs font-medium text-muted-foreground">{summaryWord}</p>
			{/if}
		</div>
		{#if onDismiss !== undefined && !loading}
			<Card.Action>
				<Button.Root
					variant="ghost"
					size="icon-sm"
					onclick={() => onDismiss?.()}
					aria-label={dismissLabel}
					title={dismissLabel}
				>
					<XIcon class="size-4" aria-hidden="true" />
				</Button.Root>
			</Card.Action>
		{/if}
		{#if loading}
			<Skeleton class="mt-3 h-1 w-full rounded-full" aria-hidden="true" />
		{:else}
			<Progress class="mt-3" value={percent} max={100} aria-label={progressLabel} />
		{/if}
	</Card.Header>
	<Card.Content>
		{#if loading}
			<div class="flex flex-col gap-3" aria-hidden="true">
				<Skeleton class="h-5 w-3/4" />
				<Skeleton class="h-5 w-2/3" />
				<Skeleton class="h-5 w-1/2" />
			</div>
			<span class="sr-only">{loadingLabel}</span>
		{:else if steps.length > 0}
			<ul class="grid gap-1 @lg:grid-cols-2">
				{#each steps as step (step.id)}
					{@const config = stateConfig[step.state]}
					{@const Icon = config.icon}
					<li class="flex min-w-0 items-start gap-2.5 py-1.5">
						<Icon class={cn('mt-0.5 size-4 shrink-0', config.className)} aria-hidden="true" />
						<div class="flex min-w-0 flex-1 flex-col items-start justify-between gap-2 @lg:flex-row @lg:gap-3">
							<div class="min-w-0">
								{#if step.href !== undefined && step.actionLabel === undefined}
									<a
										href={step.href}
										class="rounded-sm text-sm font-medium underline-offset-4 outline-none hover:underline focus-visible:ring-2 focus-visible:ring-ring"
									>
										<span class="wrap-anywhere">{step.label}</span>
									</a>
								{:else}
									<span class="text-sm font-medium">
										<span class="wrap-anywhere">{step.label}</span>
									</span>
								{/if}
								<p class={cn('text-xs font-medium', config.className)}>{stateLabel(step.state)}</p>
								{#if step.detail !== undefined}
									<p class="text-xs break-words text-muted-foreground [overflow-wrap:anywhere]">{step.detail}</p>
								{/if}
							</div>
							{#if step.href !== undefined && step.actionLabel !== undefined}
								<Button.Root variant="link" size="sm" href={step.href} class="shrink-0 self-start">
									{step.actionLabel}
								</Button.Root>
							{/if}
						</div>
					</li>
				{/each}
			</ul>
		{:else}
			<p class="text-sm text-muted-foreground">{emptyText}</p>
		{/if}
	</Card.Content>
</Card.Root>
