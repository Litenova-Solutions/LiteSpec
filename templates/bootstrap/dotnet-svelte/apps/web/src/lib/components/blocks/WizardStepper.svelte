<script lang="ts" module>
	import type { WizardStep, WizardStepStatus } from './workflow-helpers.js';

	export type { WizardStep, WizardStepStatus };
</script>

<script lang="ts">
	import { resolveWizardStatus, stepProgressPercent } from './workflow-helpers.js';
	import BanIcon from '@lucide/svelte/icons/ban';
	import CheckIcon from '@lucide/svelte/icons/check';
	import MinusIcon from '@lucide/svelte/icons/minus';
	import XIcon from '@lucide/svelte/icons/x';
	import { cn } from '#lib/utils.js';

	let {
		steps,
		currentStep = undefined,
		finished = false,
		onStepClick = undefined,
		ariaLabel = 'Wizard progress',
		stepOfLabel = (current: number, total: number): string => `Step ${current} of ${total}`,
		goToStepLabel = (title: string): string => `Go to step: ${title}`,
		failedLabel = 'Failed',
		optionalLabel = 'Optional',
		completedLabel = 'completed',
		skippedLabel = 'skipped',
		upcomingLabel = 'upcoming',
		class: className = ''
	}: {
		steps: readonly WizardStep[];
		currentStep?: number | undefined;
		finished?: boolean | undefined;
		onStepClick?: ((index: number) => void) | undefined;
		ariaLabel?: string | undefined;
		stepOfLabel?: ((current: number, total: number) => string) | undefined;
		goToStepLabel?: ((title: string) => string) | undefined;
		failedLabel?: string | undefined;
		optionalLabel?: string | undefined;
		// Accessible state word of a completed step.
		completedLabel?: string | undefined;
		// Accessible state word of a skipped step.
		skippedLabel?: string | undefined;
		// Accessible state word of an upcoming step.
		upcomingLabel?: string | undefined;
		class?: string | undefined;
	} = $props();

	const isFinished = $derived(finished === true);
	const total = $derived(steps.length);

	function isClickable(status: WizardStepStatus): boolean {
		return status === 'complete' || status === 'skipped' || status === 'error';
	}

	function statusSuffix(status: WizardStepStatus): string {
		switch (status) {
			case 'complete':
				return `(${completedLabel})`;
			case 'upcoming':
				return `(${upcomingLabel})`;
			case 'error':
				return `(${failedLabel})`;
			case 'skipped':
				return `(${skippedLabel})`;
			case 'disabled':
				return '(disabled)';
			case 'current':
				return '';
		}
	}

	function stepAriaLabel(step: WizardStep, status: WizardStepStatus): string {
		const suffix = statusSuffix(status);
		const base = goToStepLabel(step.title);
		return suffix === '' ? base : `${base} ${suffix}`;
	}

	function markerClass(status: WizardStepStatus): string {
		switch (status) {
			case 'complete':
				return 'border-primary/25 bg-primary/12 text-primary';
			case 'current':
				return 'border-primary bg-primary text-primary-foreground';
			case 'error':
				return 'border-destructive/30 bg-destructive/10 text-destructive';
			case 'skipped':
				return 'border-border bg-muted text-muted-foreground';
			case 'upcoming':
				return 'border-border text-muted-foreground';
			case 'disabled':
				return 'border-border text-muted-foreground';
		}
	}

	function titleClass(status: WizardStepStatus): string {
		switch (status) {
			case 'current':
				return 'text-foreground font-semibold';
			case 'complete':
				return 'text-foreground font-medium';
			case 'error':
				return 'text-foreground font-medium';
			case 'skipped':
				return 'text-muted-foreground font-medium';
			case 'upcoming':
				return 'text-muted-foreground font-medium';
			case 'disabled':
				return 'text-muted-foreground font-medium';
		}
	}

	const resolvedSteps = $derived(
		steps.map((step, index) => ({
			step,
			status: resolveWizardStatus(step, index, total, currentStep, isFinished)
		}))
	);
	const currentResolvedIndex = $derived(
		resolvedSteps.findIndex((resolved) => resolved.status === 'current')
	);
	const displayedIndex = $derived(
		isFinished
			? Math.max(total - 1, 0)
			: currentResolvedIndex >= 0
				? currentResolvedIndex
				: currentStep !== undefined
					? Math.min(Math.max(Math.trunc(currentStep), 0), Math.max(total - 1, 0))
					: 0
	);
	const displayedStep = $derived(displayedIndex + 1);
	const activeStep = $derived(steps[displayedIndex]);
	const activeStatus = $derived(resolvedSteps[displayedIndex]?.status);
	const hasErrorStep = $derived(resolvedSteps.some((resolved) => resolved.status === 'error'));
	const progressPercent = $derived(
		stepProgressPercent(
			resolvedSteps.map((resolved) => resolved.status),
			isFinished
		)
	);
	const activeLabel = $derived(
		`${stepOfLabel(displayedStep, total)}: ${activeStep?.title ?? ''}${
			activeStatus === 'error' ? ` (${failedLabel})` : ''
		}`
	);
</script>

{#snippet stepContent(step: WizardStep, status: WizardStepStatus, stepNumber: number)}
	<span
		class={cn(
			'flex size-6 shrink-0 items-center justify-center rounded-full border text-xs font-medium tabular-nums',
			markerClass(status)
		)}
		aria-hidden="true"
	>
		{#if status === 'complete'}
			<CheckIcon class="size-3.5" aria-hidden="true" />
		{:else if status === 'error'}
			<XIcon class="size-3.5" aria-hidden="true" />
		{:else if status === 'skipped'}
			<MinusIcon class="size-3.5" aria-hidden="true" />
		{:else if status === 'disabled'}
			<BanIcon class="size-3.5" aria-hidden="true" />
		{:else}
			{stepNumber}
		{/if}
	</span>
	<span class="min-w-0 flex-1">
		<span class={cn('flex items-baseline gap-1 text-xs', titleClass(status))} title={step.title}>
			<span class="min-w-0 truncate"><span class="sr-only">{stepOfLabel(stepNumber, total)}: </span>{step.title}</span>
			{#if step.optional}<span class="shrink-0 font-normal text-muted-foreground">({optionalLabel})</span>{/if}
			{#if statusSuffix(status) !== ''}<span class="sr-only">{statusSuffix(status)}</span>{/if}
		</span>
		{#if step.description}
			<span class="text-muted-foreground block truncate text-xs" title={step.description}>
				{step.description}
			</span>
		{/if}
		{#if status === 'error'}
			<span class="text-destructive block truncate text-xs font-medium">{failedLabel}</span>
		{/if}
	</span>
{/snippet}

{#if steps.length > 0}
	<nav aria-label={ariaLabel} class={cn('@container w-full min-w-0', className)}>
		<div class="space-y-2 pb-3">
			<div class="flex items-center justify-between gap-2 text-xs">
				<span class="min-w-0 truncate font-medium" title={activeStep?.title}>{activeLabel}</span>
				<span class="shrink-0 text-muted-foreground tabular-nums">{progressPercent}%</span>
			</div>
			<div
				role="progressbar"
				aria-label={ariaLabel}
				aria-valuemin={0}
				aria-valuemax={100}
				aria-valuenow={progressPercent}
				aria-valuetext={`${progressPercent}%`}
				class="h-1.5 w-full overflow-hidden rounded-full bg-muted"
			>
				<div
					class={cn(
						'h-full rounded-full transition-[width] motion-reduce:transition-none',
						hasErrorStep ? 'bg-destructive' : 'bg-primary'
					)}
					style="width: {progressPercent}%"
				></div>
			</div>
		</div>

		<ol class="flex flex-col border-y border-border @md:flex-row">
			{#each resolvedSteps as resolved, index (resolved.step.id)}
				{@const step = resolved.step}
				{@const status = resolved.status}
				{@const stepNumber = index + 1}
				{@const isCurrent = status === 'current'}
				{@const clickable = onStepClick !== undefined && isClickable(status)}
				<li
					class={cn(
						'border-border relative min-w-0 flex-1 border-b last:border-b-0 @md:border-e @md:border-b-0 @md:last:border-e-0',
						isCurrent && 'bg-muted/25'
					)}
					aria-current={isCurrent ? 'step' : undefined}
				>
					{#if clickable}
						<button
							type="button"
							onclick={() => onStepClick?.(index)}
							aria-label={stepAriaLabel(step, status)}
							class="flex min-h-11 w-full items-start gap-3 px-4 py-3 text-start transition-colors hover:bg-muted/35 focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset motion-reduce:transition-none"
						>
							{@render stepContent(step, status, stepNumber)}
						</button>
					{:else}
						<div class="flex items-start gap-3 px-4 py-3">
							{@render stepContent(step, status, stepNumber)}
						</div>
					{/if}
					{#if isCurrent}
						<span class="bg-primary absolute inset-x-0 bottom-0 h-0.5" aria-hidden="true"></span>
					{/if}
				</li>
			{/each}
		</ol>
	</nav>
{/if}
