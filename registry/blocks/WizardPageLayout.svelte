<script lang="ts">
	import PageFrame from './PageFrame.svelte';
	import type { PageFrameState } from './PageFrame.svelte';
	import WizardStepper from './WizardStepper.svelte';
	import type { WizardStep } from './WizardStepper.svelte';
	import ReadinessChecklist from './ReadinessChecklist.svelte';
	import type { ReadinessStep } from './ReadinessChecklist.svelte';
	import {
		wizardCompletedCount,
		wizardIsLastStep,
		wizardShowsBack,
		wizardSubmitLabel
	} from './layout-flow-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import LoaderCircleIcon from '@lucide/svelte/icons/loader-circle';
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
		hideHeader = false,
		steps,
		currentStep = 0,
		finished = false,
		onStepClick = undefined,
		stepperAriaLabel = undefined,
		readiness = undefined,
		alert = undefined,
		footerActions = undefined,
		nextLabel = 'Next',
		submitLabel = 'Submit',
		submitPendingLabel = undefined,
		onBack = undefined,
		onNext = undefined,
		onSubmit = undefined,
		submitting = false,
		showBackOnFirstStep = false,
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
		hideHeader?: boolean | undefined;
		steps: readonly WizardStep[];
		currentStep?: number | undefined;
		finished?: boolean | undefined;
		onStepClick?: ((index: number) => void) | undefined;
		stepperAriaLabel?: string | undefined;
		readiness?:
			| {
					title: string;
					progressLabel: string;
					completedCount: number;
					steps: readonly ReadinessStep[];
					onDismiss?: (() => void) | undefined;
					dismissLabel?: string | undefined;
					loading?: boolean | undefined;
			  }
			| undefined;
		alert?: Snippet | undefined;
		footerActions?: Snippet | undefined;
		nextLabel?: string | undefined;
		submitLabel?: string | undefined;
		submitPendingLabel?: string | undefined;
		onBack?: (() => void) | undefined;
		onNext?: (() => void) | undefined;
		onSubmit?: (() => void) | undefined;
		submitting?: boolean | undefined;
		showBackOnFirstStep?: boolean | undefined;
		children?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const isLastStep = $derived(wizardIsLastStep(currentStep, steps.length, finished));
	const showBack = $derived(
		wizardShowsBack(currentStep, onBack !== undefined, showBackOnFirstStep === true)
	);
	const submitDisplayLabel = $derived(
		wizardSubmitLabel(submitting === true, submitLabel, submitPendingLabel)
	);
</script>

{#snippet stepper()}
	<WizardStepper
		{steps}
		{currentStep}
		{finished}
		onStepClick={onStepClick}
		ariaLabel={stepperAriaLabel}
	/>
{/snippet}

{#snippet readinessBlock()}
	{#if readiness !== undefined}
		<ReadinessChecklist
			title={readiness.title}
			progressLabel={readiness.progressLabel}
			completedCount={wizardCompletedCount(readiness.completedCount, steps.length)}
			totalCount={steps.length}
			steps={readiness.steps}
			onDismiss={readiness.onDismiss}
			dismissLabel={readiness.dismissLabel}
			loading={readiness.loading}
		/>
	{/if}
{/snippet}

{#snippet alertBlock()}
	{#if alert !== undefined}
		<div class="min-w-0">
			{@render alert()}
		</div>
	{/if}
{/snippet}

{#snippet stepCard()}
	<Card.Root>
		<Card.Content>
			{@render children?.()}
		</Card.Content>
	</Card.Root>
{/snippet}

{#snippet footerBar()}
	<div
		class="sticky bottom-0 flex flex-wrap items-center gap-2 border-t border-border bg-background pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))]"
		aria-busy={submitting || undefined}
	>
		{#if footerActions !== undefined}
			{@render footerActions()}
		{:else}
			{#if showBack}
				<Button
					variant="outline"
					class="min-h-11 @md:min-h-8"
					disabled={submitting}
					onclick={() => onBack?.()}
				>
					{backLabel}
				</Button>
			{/if}
			<div class="ms-auto flex items-center gap-2">
				{#if !isLastStep && onNext !== undefined}
					<Button class="min-h-11 @md:min-h-8" disabled={submitting} onclick={() => onNext?.()}>
						{nextLabel}
					</Button>
				{:else if isLastStep && onSubmit !== undefined}
					<Button class="min-h-11 @md:min-h-8" disabled={submitting} onclick={() => onSubmit?.()}>
						{#if submitting}
							<LoaderCircleIcon
								class="size-4 animate-spin motion-reduce:animate-none"
								aria-hidden="true"
							/>
						{/if}
						{submitDisplayLabel}
					</Button>
				{/if}
			</div>
		{/if}
	</div>
{/snippet}

<div class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		{title}
		{hideHeader}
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
		<div class="w-full max-w-3xl space-y-4">
			{@render stepper()}
			{@render readinessBlock()}
			{@render alertBlock()}
			{@render stepCard()}
			{@render footerBar()}
		</div>
	</PageFrame>
</div>
