<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { DateTimeFieldConfig, FormFieldsLabels, FormEntryFormats, FormFieldLineItems, FormFieldUpload } from './FormFields.svelte';
	import type { UnsavedChangesLabels } from './UnsavedChangesGuard.svelte';
	import type { FormContractEntry, FormField, FormRefusal, FormValues, TemplateCommand, TemplateState } from './template-helpers.js';

	export type { FormContractEntry };

	// The part of a form screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough. `form` is the first
	// submitted command; `forms` lists every submitted command in record order.
	export interface FormContract {
		form?: {
			command: string;
			fields: readonly FormField[];
		};
		forms?: readonly FormContractEntry[];
		states: readonly TemplateState[];
	}

	export interface FormPageLabels {
		title: string;
		description?: string;
		back?: string;
		// Keyed by field name. A nested field is keyed by its path, such as address.city.
		fields: FormFieldsLabels;
		// Text of the two parts of a money field.
		moneyParts?: { amount: string; currency: string };
		submit: string;
		submitting: string;
		required?: (label: string) => string;
		invalid?: (label: string) => string;
		errorSummaryTitle?: string;
		leave: UnsavedChangesLabels;
		states: Partial<Record<TemplateState, { title: string; description?: string; action?: string }>>;
	}
</script>

<script lang="ts">
	import { untrack } from 'svelte';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';
	import ErrorSummary, { type ErrorSummaryItem } from './ErrorSummary.svelte';
	import FormFields from './FormFields.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import Stack from './Stack.svelte';
	import UnsavedChangesGuard from './UnsavedChangesGuard.svelte';
	import {
		draftChanged,
		drawnFieldsOf,
		summaryTargetOf,
		formErrorItemsOf,
		labelFor,
		lineValidationsOf,
		messagesByFieldOf,
		payloadOf,
		readForcedState,
		routeBoundNamesOf,
		validationErrorsOf
	} from './template-helpers.js';

	let {
		contract,
		entryFormats,
		locale = undefined,
		labels,
		values = $bindable({}),
		commandId = $bindable(undefined),
		errors = {},
		refusal = undefined,
		state: stateProp = 'ready',
		commands = [],
		options = {},
		uploads = {},
		lineItems = {},
		dateTimes = {},
		review = undefined,
		onSubmit,
		documentTitle = undefined,
		backHref = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		class: className = ''
	}: {
		contract: FormContract;
		entryFormats: FormEntryFormats;
		// Locale of the date fields, passed to the form fields. Without one, each date input uses the runtime locale.
		locale?: string | undefined;
		labels: FormPageLabels;
		values?: FormValues;
		// The submitted command whose fields the page draws and carries as data-command.
		// Unset, the contract form is drawn, so a single-command screen needs no choice.
		commandId?: string | undefined;
		errors?: Record<string, string>;
		refusal?: FormRefusal | undefined;
		state?: TemplateState | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		// The options of each reference field, by field name.
		options?: Record<string, readonly ComboboxOption[]> | undefined;
		// The upload of each file field, and the line configuration of each list, by field name.
		uploads?: Record<string, FormFieldUpload> | undefined;
		lineItems?: Record<string, FormFieldLineItems> | undefined;
		// The configuration of each date-time field, by field name.
		dateTimes?: Record<string, DateTimeFieldConfig> | undefined;
		review?: Snippet | undefined;
		onSubmit: (values: FormValues) => void | Promise<void>;
		// Builds the document title from the page title. Without it the template sets no title.
		documentTitle?: ((title: string) => string) | undefined;
		backHref?: string | undefined;
		// The guard action of the signed-out, no-business and forbidden states, forwarded to the frame.
		// Without them the guard copy of the drawn state stands, with no action button.
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		class?: string | undefined;
	} = $props();

	// The draft as the form was first drawn. A save that keeps the page calls markSaved.
	let initial = $state<FormValues>(untrack(() => $state.snapshot(values) as FormValues));
	// The submitted command the page draws: commandId selects among contract.forms,
	// else the contract form, else the first of contract.forms.
	const activeForm = $derived(
		(commandId !== undefined ? contract.forms?.find((entry) => entry.command === commandId) : undefined) ??
			(commandId !== undefined && contract.form?.command === commandId ? contract.form : undefined) ??
			contract.form ??
			contract.forms?.[0]
	);
	// A route-bound field takes no part in the unsaved-changes comparison: the route fills it, not the reader.
	const dirty = $derived(draftChanged(initial, values, routeBoundNamesOf(activeForm?.fields ?? [])));

	// The states this template draws. A forced state from the address is honored only when the contract allows it.
	const drawable = $derived<readonly TemplateState[]>(
		(['ready', 'submitting', 'refused', 'error', 'forbidden'] as const).filter(
			(token) => token === 'ready' || contract.states.includes(token)
		)
	);
	let forced = $state<TemplateState | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<TemplateState>(forced ?? stateProp);
	// Guard states come from the session, never from the address, so they pass through to the frame unforced.
	const frameState = $derived<PageFrameState>(
		shown === 'forbidden' || shown === 'signedOut' || shown === 'noBusiness' ? shown : 'ready'
	);
	const guardCopy = $derived(
		shown === 'signedOut'
			? labels.states.signedOut
			: shown === 'noBusiness'
				? labels.states.noBusiness
				: labels.states.forbidden
	);

	// Submitting holds the form: a second submit does nothing until the first returns.
	let busy = $state(false);
	const locked = $derived(busy || shown === 'submitting');

	// Problems found by the template on the last submit, and the attempt that found them.
	let localErrors = $state<Record<string, string>>({});
	let attempt = $state(0);

	const fields = $derived(activeForm?.fields ?? []);
	const drawnFields = $derived(drawnFieldsOf(fields));
	const requiredText = $derived(labels.required ?? ((label: string) => `Enter ${label.toLowerCase()}`));
	const invalidText = $derived(labels.invalid ?? ((label: string) => `${label} is not valid`));

	function labelOf(name: string): string {
		return labelFor(name, labels.fields[name]?.label);
	}

	const items = $derived(
		formErrorItemsOf(fields, { ...errors, ...localErrors }, refusal)
	);
	const summaryItems = $derived<ErrorSummaryItem[]>(
		items.map((item) => ({ target: summaryTargetOf(fields, item), text: item.text }))
	);
	const messageByField = $derived(messagesByFieldOf(items));

	async function submit(event: SubmitEvent): Promise<void> {
		event.preventDefault();
		if (locked) return;
		localErrors = validationErrorsOf(fields, values, labelOf, {
			required: requiredText,
			invalid: invalidText,
			lines: lineValidationsOf(lineItems)
		});
		attempt += 1;
		if (Object.keys(localErrors).length > 0) return;
		busy = true;
		try {
			await onSubmit(payloadOf($state.snapshot(values) as FormValues));
		} finally {
			busy = false;
		}
	}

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

	$effect(() => {
		if (documentTitle !== undefined) document.title = documentTitle(labels.title);
	});

	const errorCopy = $derived(labels.states.error);
</script>

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		description={labels.description}
		backHref={backHref}
		backLabel={labels.back ?? 'Back'}
		state={frameState}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		{guardActionHref}
		guardActionLabel={guardActionLabel ?? guardCopy?.action}
	>
		{#if shown === 'error' && errorCopy !== undefined}
			<div class="mb-6 w-full max-w-form-body min-w-0">
				<Alert.Root variant="destructive">
					<Alert.Title>{errorCopy.title}</Alert.Title>
					{#if errorCopy.description !== undefined}
						<Alert.Description>{errorCopy.description}</Alert.Description>
					{/if}
				</Alert.Root>
			</div>
		{/if}

		<form class="flex w-full max-w-form-body min-w-0 flex-col gap-section" onsubmit={submit} novalidate>
			<Stack gap="section">
				{#if summaryItems.length > 0}
					<div data-region="error-summary">
						{#key attempt}
							<ErrorSummary title={labels.errorSummaryTitle} items={summaryItems} />
						{/key}
					</div>
				{/if}

				{#if drawnFields.length > 0}
					<div data-region="field-groups">
						<FormFields
							{fields}
							bind:values
							errors={messageByField}
							labels={labels.fields}
							{options}
							{uploads}
							{lineItems}
							{dateTimes}
							{entryFormats}
							{locale}
							moneyParts={labels.moneyParts}
							disabled={locked}
						/>
					</div>
				{/if}

				{#if review !== undefined}
					<div data-region="review">
						{@render review()}
					</div>
				{/if}

				<div data-region="actions" class="flex flex-wrap items-center gap-3">
					<Button type="submit" disabled={locked} data-command={activeForm?.command} aria-busy={locked}>
						{locked ? labels.submitting : labels.submit}
					</Button>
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
				</div>
			</Stack>
		</form>
	</PageFrame>

	<UnsavedChangesGuard bind:this={unsaved} {dirty} labels={labels.leave} />
</div>
