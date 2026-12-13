<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { DateTimeFieldConfig, FormFieldsLabels, FormEntryFormats, FormFieldLineItems, FormFieldUpload } from './FormFields.svelte';
	import type { UnsavedChangesLabels } from './UnsavedChangesGuard.svelte';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from './template-helpers.js';
	import type { MomentPattern } from './value-format.js';
	import type { WizardPageStep, WizardReviewLabels } from './workflow-helpers.js';

	export type { WizardPageStep };

	// The part of a wizard screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface WizardContract {
		form: {
			command: string;
			fields: readonly FormField[];
		};
		states: readonly TemplateState[];
	}

	export interface WizardEntryFormats extends FormEntryFormats {
		moment: MomentPattern;
	}

	export interface WizardPageLabels {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		// Text of the back link in the header, and of the back button of a step.
		back: string;
		previous: string;
		next: string;
		// Accessible name of the step list. Defaults to Wizard progress.
		progress?: string;
		// Keyed by field name. A nested field is keyed by its path, such as address.city.
		fields: FormFieldsLabels;
		moneyParts?: { amount: string; currency: string };
		review: WizardReviewLabels & { heading: string };
		submit: string;
		submitting: string;
		required?: (label: string) => string;
		invalid?: (label: string) => string;
		errorSummaryTitle?: string;
		leave: UnsavedChangesLabels;
		states: Partial<Record<TemplateState, { title: string; description?: string }>>;
	}

	export interface WizardRefusal {
		// The field the rule governs. The sentence sits beside it; without one, the sentence stands in the summary alone.
		field?: string;
		text: string;
	}
</script>

<script lang="ts">
	import { untrack } from 'svelte';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';
	import ErrorSummary, { type ErrorSummaryItem } from './ErrorSummary.svelte';
	import FactList from './FactList.svelte';
	import FormFields from './FormFields.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import Stack from './Stack.svelte';
	import UnsavedChangesGuard from './UnsavedChangesGuard.svelte';
	import WizardStepper from './WizardStepper.svelte';
	import { wizardIsLastStep, wizardSubmitLabel } from './layout-flow-helpers.js';
	import {
		draftChanged,
		routeBoundNamesOf,
		summaryTargetOf,
		formErrorItemsOf,
		labelFor,
		lineCellOf,
		lineValidationsOf,
		messagesByFieldOf,
		payloadOf,
		readForcedState,
		validationErrorsOf
	} from './template-helpers.js';
	import {
		fileUnitsOf,
		firstStepWithErrorOf,
		reviewFactsOf,
		reviewLinesOf,
		stepFieldsOf,
		stepIndexOf
	} from './workflow-helpers.js';

	let {
		contract,
		entryFormats,
		labels,
		steps,
		values = $bindable({}),
		stepId = $bindable(undefined),
		errors = {},
		refusal = undefined,
		state: stateProp = 'ready',
		commands = [],
		options = {},
		uploads = {},
		lineItems = {},
		dateTimes = {},
		backHref = undefined,
		alert = undefined,
		readiness = undefined,
		stepContent = undefined,
		review = undefined,
		onSubmit,
		class: className = '',
	}: {
		contract: WizardContract;
		entryFormats: WizardEntryFormats;
		labels: WizardPageLabels;
		// The steps in order. The last step is the review that the final command follows.
		steps: readonly WizardPageStep[];
		values?: FormValues;
		// The id of the step the page is on. Unset or unknown, the page starts on its first step.
		stepId?: string | undefined;
		// The message of each field that has one, by field name.
		errors?: Record<string, string>;
		refusal?: WizardRefusal | undefined;
		state?: TemplateState | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		// The options of each reference field, by field name.
		options?: Record<string, readonly ComboboxOption[]> | undefined;
		// The upload of each file field, and the line configuration of each list, by field name.
		uploads?: Record<string, FormFieldUpload> | undefined;
		lineItems?: Record<string, FormFieldLineItems> | undefined;
		// The configuration of each date-time field, by field name.
		dateTimes?: Record<string, DateTimeFieldConfig> | undefined;
		backHref?: string | undefined;
		// Drawn above the step list, such as a notice about the whole wizard.
		alert?: Snippet | undefined;
		// Drawn below the step list, such as a readiness checklist.
		readiness?: Snippet | undefined;
		// Drawn for a step that asks no field, with the id of the step.
		stepContent?: Snippet<[string]> | undefined;
		// Replaces the answers of the review step.
		review?: Snippet | undefined;
		onSubmit: (values: FormValues) => void | Promise<void>;
		class?: string | undefined;
	} = $props();

	// The draft as the wizard was first drawn. A save that keeps the page calls markSaved.
	let initial = $state<FormValues>(untrack(() => $state.snapshot(values) as FormValues));
	const dirty = $derived(draftChanged(initial, values, routeBoundNamesOf(contract.form.fields)));

	// The states this template draws. A forced state from the address is honored only when the contract allows it.
	const drawable = $derived<readonly TemplateState[]>(
		(['ready', 'loading', 'submitting', 'refused', 'error', 'forbidden'] as const).filter(
			(token) => token === 'ready' || contract.states.includes(token),
		),
	);
	let forced = $state<TemplateState | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<TemplateState>(forced ?? stateProp);
	const frameState = $derived<PageFrameState>(shown === 'forbidden' ? 'forbidden' : 'ready');

	// Submitting holds the wizard: nothing moves and no second submit starts until the first returns.
	let busy = $state(false);
	const locked = $derived(busy || shown === 'submitting');

	const index = $derived(stepIndexOf(steps, stepId));
	const current = $derived(steps[index]);
	const isLast = $derived(wizardIsLastStep(index, steps.length, false));
	const currentFields = $derived(stepFieldsOf(contract.form.fields, current?.fields ?? []));
	const stepperSteps = $derived(steps.map((step) => ({ id: step.id, title: step.label })));

	// Problems found by the template on the last Next or submit, and the attempt that found them.
	let localErrors = $state<Record<string, string>>({});
	let attempt = $state(0);

	function labelOf(name: string): string {
		return labelFor(name, labels.fields[name]?.label);
	}

	const messages = $derived({
		required: labels.required ?? ((label: string) => `Enter ${label.toLowerCase()}`),
		invalid: labels.invalid ?? ((label: string) => `${label} is not valid`),
		lines: lineValidationsOf(lineItems),
	});

	// The refusal sits beside its field only on the step that asks that field; on another step it stands in the summary.
	const refusalHere = $derived<WizardRefusal | undefined>(
		refusal === undefined
			? undefined
			: currentFields.some((field) => field.name === refusal.field)
				? refusal
				: { text: refusal.text },
	);
	const stepErrors = $derived<Record<string, string>>(
		Object.fromEntries(
			Object.entries({ ...errors, ...localErrors }).filter(([name]) => {
				const cell = lineCellOf(name);
				return currentFields.some((field) => field.name === name || field.name === cell?.field);
			}),
		),
	);
	const items = $derived(formErrorItemsOf(currentFields, stepErrors, refusalHere));
	const summaryItems = $derived<ErrorSummaryItem[]>(
		items.map((item) => ({ target: summaryTargetOf(currentFields, item), text: item.text })),
	);
	const messageByField = $derived(messagesByFieldOf(items));

	// The steps are the field names of every step, so the final submit checks each of them.
	const stepFieldNames = $derived(steps.flatMap((step) => [...step.fields]));

	function goTo(target: number): void {
		const step = steps[target];
		if (step === undefined) return;
		stepId = step.id;
		localErrors = {};
	}

	// Back moves without a check; the answers of the step stay in the draft.
	function goBack(): void {
		if (locked) return;
		goTo(index - 1);
	}

	// The stepper returns to a step that came before the current one, and never skips ahead.
	function goToEarlierStep(target: number): void {
		if (target < index) goTo(target);
	}

	// Next checks the fields of the current step and moves on only when they all pass.
	function goNext(): void {
		if (locked) return;
		localErrors = validationErrorsOf(currentFields, values, labelOf, messages);
		attempt += 1;
		if (Object.keys(localErrors).length > 0) return;
		goTo(index + 1);
	}

	// The final command checks every step. A failing field moves the page to its step and keeps the messages.
	async function submitAll(): Promise<void> {
		if (locked) return;
		const found = validationErrorsOf(stepFieldsOf(contract.form.fields, stepFieldNames), values, labelOf, messages);
		attempt += 1;
		localErrors = found;
		if (Object.keys(found).length > 0) {
			const target = firstStepWithErrorOf(steps, found);
			if (target >= 0) stepId = steps[target]?.id;
			return;
		}
		busy = true;
		try {
			await onSubmit(payloadOf($state.snapshot(values) as FormValues));
		} finally {
			busy = false;
		}
	}

	// Enter in a field of an answering step is Next; on the review step it is the final command.
	function onFormSubmit(event: SubmitEvent): void {
		event.preventDefault();
		if (isLast) void submitAll();
		else goNext();
	}

	const reviewFacts = $derived(
		reviewFactsOf({
			steps,
			fields: contract.form.fields,
			values,
			labels: labels.fields,
			options,
			fileUnits: fileUnitsOf(uploads),
			lines: reviewLinesOf(lineItems),
			review: labels.review,
			onChange: (id) => goTo(steps.findIndex((step) => step.id === id)),
		}),
	);

	// The unsaved-changes guard lives in UnsavedChangesGuard; this page asks it through guard(proceed).
	let unsaved = $state<{ guard: (proceed: () => void) => void } | undefined>(undefined);

	/**
	 * Runs proceed when the draft is unchanged. Otherwise asks the user to stay or leave, and runs proceed only on leave.
	 * @param proceed the navigation the route wants to make.
	 */
	export function guard(proceed: () => void): void {
		unsaved?.guard(proceed);
	}

	/** Takes the draft as saved, so the guard and the unload warning stop until it changes again. */
	export function markSaved(): void {
		initial = $state.snapshot(values) as FormValues;
	}
</script>

{#snippet summary()}
	{#if summaryItems.length > 0}
		{#key attempt}
			<ErrorSummary title={labels.errorSummaryTitle} items={summaryItems} />
		{/key}
	{/if}
{/snippet}

{#snippet stepsRegion()}
	<div data-region="steps" class="grid min-w-0 gap-group">
		{#if shown === 'error' && labels.states.error !== undefined}
			<Alert.Root variant="destructive">
				<Alert.Title>{labels.states.error.title}</Alert.Title>
				{#if labels.states.error.description !== undefined}
					<Alert.Description>{labels.states.error.description}</Alert.Description>
				{/if}
			</Alert.Root>
		{/if}
		{#if alert !== undefined}
			{@render alert()}
		{/if}
		<WizardStepper steps={stepperSteps} currentStep={index} ariaLabel={labels.progress} onStepClick={goToEarlierStep} />
		{#if readiness !== undefined}
			{@render readiness()}
		{/if}
	</div>
{/snippet}

{#snippet currentStepRegion()}
	<div data-region="current-step" class="flex min-w-0 flex-col gap-group">
		{@render summary()}
		{#if shown === 'loading'}
			<div role="status" aria-busy="true" class="grid gap-3">
				<Skeleton class="h-9 w-full" />
				<Skeleton class="h-9 w-2/3" />
				{#if labels.states.loading !== undefined}
					<span class="sr-only">{labels.states.loading.title}</span>
				{/if}
			</div>
		{:else if currentFields.length > 0}
			<FormFields
				fields={currentFields}
				bind:values
				errors={messageByField}
				labels={labels.fields}
				{options}
				{uploads}
				{lineItems}
				{dateTimes}
				{entryFormats}
				moneyParts={labels.moneyParts}
				disabled={locked}
			/>
		{:else if stepContent !== undefined && current !== undefined}
			{@render stepContent(current.id)}
		{/if}
	</div>
{/snippet}

{#snippet reviewRegion()}
	<div data-region="review" class="flex min-w-0 flex-col gap-group">
		{@render summary()}
		{#if review !== undefined}
			{@render review()}
		{:else}
			<h2 class="text-section-title break-words">{labels.review.heading}</h2>
			<FactList facts={reviewFacts} {entryFormats} />
		{/if}
	</div>
{/snippet}

{#snippet actionsRegion()}
	<div data-region="actions" class="flex flex-wrap items-center gap-3">
		{#if index > 0}
			<Button type="button" variant="outline" disabled={locked} onclick={goBack}>{labels.previous}</Button>
		{/if}
		{#each commands as command (command.id)}
			<Button
				variant="outline"
				href={command.href}
				type={command.href === undefined ? 'button' : undefined}
				onclick={command.onclick}
				disabled={command.disabled}
				data-command={command.id}>{command.label}</Button
			>
		{/each}
		{#if isLast}
			<Button type="submit" class="ms-auto" disabled={locked} aria-busy={locked} data-command={contract.form.command}>
				{wizardSubmitLabel(locked, labels.submit, labels.submitting)}
			</Button>
		{:else}
			<Button type="submit" class="ms-auto" disabled={locked}>{labels.next}</Button>
		{/if}
	</div>
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		documentTitle={labels.documentTitle}
		description={labels.description}
		{backHref}
		backLabel={labels.back}
		state={frameState}
		guardTitle={labels.states.forbidden?.title}
		guardDescription={labels.states.forbidden?.description}
	>
		<form class="flex w-full max-w-form-body min-w-0 flex-col gap-section" onsubmit={onFormSubmit} novalidate>
			<Stack gap="section">
				{@render stepsRegion()}
				{#if isLast}
					{@render reviewRegion()}
				{:else}
					{@render currentStepRegion()}
				{/if}
				{@render actionsRegion()}
			</Stack>
		</form>
	</PageFrame>

	<UnsavedChangesGuard bind:this={unsaved} {dirty} labels={labels.leave} />
</div>
