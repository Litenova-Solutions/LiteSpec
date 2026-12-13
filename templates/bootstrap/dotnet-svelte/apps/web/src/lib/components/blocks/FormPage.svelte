<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { MultiSelectOption } from './MultiSelectCombobox.svelte';
	import type { MoneyPattern } from './value-format.js';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from './template-helpers.js';

	// The part of a form screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface FormContract {
		form: {
			command: string;
			fields: readonly FormField[];
		};
		states: readonly TemplateState[];
	}

	export interface FormEntryFormats {
		money: MoneyPattern;
	}

	export interface FormFieldLabels {
		label: string;
		hint?: string;
		placeholder?: string;
		// Text by choice value, for a choice field.
		choices?: Record<string, string>;
	}

	export interface FormPageLabels {
		title: string;
		description?: string;
		back?: string;
		// Keyed by field name. A nested field is keyed by its path, such as address.city.
		fields: Record<string, FormFieldLabels>;
		// Text of the two parts of a money field.
		moneyParts?: { amount: string; currency: string };
		submit: string;
		submitting: string;
		required?: (label: string) => string;
		invalid?: (label: string) => string;
		errorSummaryTitle?: string;
		leave: { title: string; description: string; stay: string; leave: string };
		states: Partial<Record<TemplateState, { title: string; description?: string }>>;
	}

	export interface FormRefusal {
		// The field the rule governs. The sentence sits beside it; without one, the sentence stands in the summary alone.
		field?: string;
		text: string;
	}
</script>

<script lang="ts">
	import { untrack } from 'svelte';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Checkbox } from '#lib/components/ui/checkbox/index.js';
	import {
		Field,
		FieldDescription,
		FieldError,
		FieldLabel,
		FieldLegend,
		FieldSet
	} from '#lib/components/ui/field/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { NativeSelect, NativeSelectOption } from '#lib/components/ui/native-select/index.js';
	import { RadioGroup, RadioGroupItem } from '#lib/components/ui/radio-group/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';
	import Combobox from './Combobox.svelte';
	import ConfirmDialog from './ConfirmDialog.svelte';
	import DateInput from './DateInput.svelte';
	import ErrorSummary, { type ErrorSummaryItem } from './ErrorSummary.svelte';
	import MultiSelectCombobox from './MultiSelectCombobox.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import Stack from './Stack.svelte';
	import {
		controlOf,
		draftChanged,
		fieldAnchorOf,
		formErrorItemsOf,
		readForcedState,
		validationErrorsOf,
		type FormValue
	} from './template-helpers.js';
	import { formatMoney } from './value-format.js';

	let {
		contract,
		entryFormats,
		labels,
		values = $bindable({}),
		errors = {},
		refusal = undefined,
		state: stateProp = 'ready',
		commands = [],
		options = {},
		review = undefined,
		onSubmit,
		documentTitle = undefined,
		backHref = undefined,
		class: className = ''
	}: {
		contract: FormContract;
		entryFormats: FormEntryFormats;
		labels: FormPageLabels;
		values?: FormValues;
		errors?: Record<string, string>;
		refusal?: FormRefusal | undefined;
		state?: TemplateState | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		// The options of each reference field, by field name.
		options?: Record<string, readonly ComboboxOption[]> | undefined;
		review?: Snippet | undefined;
		onSubmit: (values: FormValues) => void | Promise<void>;
		// Builds the document title from the page title. Without it the template sets no title.
		documentTitle?: ((title: string) => string) | undefined;
		backHref?: string | undefined;
		class?: string | undefined;
	} = $props();

	// The draft as the form was first drawn. A save that keeps the page calls markSaved.
	let initial = $state<FormValues>(untrack(() => $state.snapshot(values) as FormValues));
	const dirty = $derived(draftChanged(initial, values));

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
	const frameState = $derived<PageFrameState>(shown === 'forbidden' ? 'forbidden' : 'ready');

	// Submitting holds the form: a second submit does nothing until the first returns.
	let busy = $state(false);
	const locked = $derived(busy || shown === 'submitting');

	// Problems found by the template on the last submit, and the attempt that found them.
	let localErrors = $state<Record<string, string>>({});
	let attempt = $state(0);

	const fields = $derived(contract.form.fields);
	const requiredText = $derived(labels.required ?? ((label: string) => `Enter ${label.toLowerCase()}`));
	const invalidText = $derived(labels.invalid ?? ((label: string) => `${label} is not valid`));

	function labelOf(name: string): string {
		return labels.fields[name]?.label ?? name.slice(name.lastIndexOf('.') + 1);
	}

	const items = $derived(
		formErrorItemsOf(fields, { ...errors, ...localErrors }, refusal)
	);
	const summaryItems = $derived<ErrorSummaryItem[]>(
		items.map((item) => ({ target: item.field === null ? null : fieldAnchorOf(item.field), text: item.text }))
	);
	const messageByField = $derived<Record<string, string>>(
		Object.fromEntries(items.flatMap((item) => (item.field === null ? [] : [[item.field, item.text]])))
	);

	function messageOf(key: string): string | undefined {
		return messageByField[key];
	}

	function describedBy(key: string, hasHint: boolean): string | undefined {
		const id = fieldAnchorOf(key);
		const parts = [hasHint ? `${id}-hint` : undefined, messageOf(key) !== undefined ? `${id}-error` : undefined];
		return parts.filter((part) => part !== undefined).join(' ') || undefined;
	}

	function textOf(key: string): string {
		const value = values[key];
		return typeof value === 'string' ? value : '';
	}

	function arrayOf(key: string): string[] {
		const value = values[key];
		return Array.isArray(value) ? value : [];
	}

	function choiceTextOf(key: string, choice: string): string {
		return labels.fields[key]?.choices?.[choice] ?? choice;
	}

	function choicesOf(field: FormField): readonly string[] {
		return field.choices ?? [];
	}

	// Money is held as two parts while the user types, and becomes one Money value once both are filled.
	let moneyDrafts = $state<Record<string, { amount: string; currency: string }>>({});

	function moneyPartOf(key: string): { amount: string; currency: string } {
		const draft = moneyDrafts[key];
		if (draft !== undefined) return draft;
		const value = values[key];
		if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
			return { amount: value.amount, currency: value.currency };
		}
		return { amount: '', currency: '' };
	}

	function setMoneyPart(key: string, part: 'amount' | 'currency', text: string): void {
		const next = { ...moneyPartOf(key), [part]: text };
		moneyDrafts = { ...moneyDrafts, [key]: next };
		const complete = next.amount.trim() !== '' && next.currency.trim() !== '';
		values[key] = complete ? { amount: next.amount.trim(), currency: next.currency.trim().toUpperCase() } : null;
	}

	function moneyPreview(key: string): string | undefined {
		const value = values[key];
		if (typeof value !== 'object' || value === null || Array.isArray(value)) return undefined;
		try {
			return formatMoney(value.amount, value.currency, entryFormats.money);
		} catch {
			return undefined;
		}
	}

	function toggleChoice(key: string, choice: string, checked: boolean): void {
		const current = arrayOf(key);
		values[key] = choicesOf(fieldOf(key)).filter((item) => (item === choice ? checked : current.includes(item)));
	}

	// The field definition behind a key. A nested key resolves through its parent object.
	function fieldOf(key: string): FormField {
		const dot = key.indexOf('.');
		const top = fields.find((field) => field.name === (dot === -1 ? key : key.slice(0, dot)));
		if (dot === -1) return top ?? { name: key, kind: 'text', required: false };
		const child = top?.fields?.find((field) => field.name === key.slice(dot + 1));
		return child ?? { name: key, kind: 'text', required: false };
	}

	function inputTypeOf(field: FormField): string {
		if (field.kind === 'email') return 'email';
		if (field.kind === 'date-time') return 'datetime-local';
		return 'text';
	}

	function inputModeOf(field: FormField): 'numeric' | 'decimal' | undefined {
		if (field.kind === 'integer') return 'numeric';
		if (field.kind === 'decimal') return 'decimal';
		return undefined;
	}

	function referenceOptionsOf(key: string): ComboboxOption[] {
		return [...(options[key] ?? [])];
	}

	function choiceOptionsOf(field: FormField): ComboboxOption[] {
		return choicesOf(field).map((choice) => ({ value: choice, label: choiceTextOf(field.name, choice) }));
	}

	function multiOptionsOf(field: FormField): MultiSelectOption[] {
		return choicesOf(field).map((choice) => ({ value: choice, label: choiceTextOf(field.name, choice) }));
	}

	function setText(key: string, text: string): void {
		values[key] = text;
	}

	function setValue(key: string, value: FormValue): void {
		values[key] = value;
	}

	async function submit(event: SubmitEvent): Promise<void> {
		event.preventDefault();
		if (locked) return;
		localErrors = validationErrorsOf(fields, values, labelOf, {
			required: requiredText,
			invalid: invalidText
		});
		attempt += 1;
		if (Object.keys(localErrors).length > 0) return;
		busy = true;
		try {
			await onSubmit($state.snapshot(values) as FormValues);
		} finally {
			busy = false;
		}
	}

	// The unsaved-changes guard. A route calls guard(proceed) before it leaves; the page asks only when the draft changed.
	let leaveOpen = $state(false);
	let pendingLeave: (() => void) | null = null;

	/**
	 * Runs proceed when the draft is unchanged. Otherwise asks the user to stay or leave, and runs proceed only on leave.
	 * @param proceed the navigation the route wants to make.
	 */
	export function guard(proceed: () => void): void {
		if (!dirty) {
			proceed();
			return;
		}
		pendingLeave = proceed;
		leaveOpen = true;
	}

	function leave(): void {
		const next = pendingLeave;
		pendingLeave = null;
		next?.();
	}

	/** Takes the draft as saved, so the guard and the unload warning stop until it changes again. */
	export function markSaved(): void {
		initial = $state.snapshot(values) as FormValues;
	}

	// While the draft is changed, leaving the tab asks the browser to confirm.
	$effect(() => {
		if (!dirty) return;
		const warn = (event: BeforeUnloadEvent) => {
			event.preventDefault();
			event.returnValue = '';
		};
		window.addEventListener('beforeunload', warn);
		return () => window.removeEventListener('beforeunload', warn);
	});

	$effect(() => {
		if (documentTitle !== undefined) document.title = documentTitle(labels.title);
	});

	const errorCopy = $derived(labels.states.error);
</script>

{#snippet control(field: FormField, key: string)}
	{@const kind = controlOf(field)}
	{@const copy = labels.fields[key]}
	{@const id = fieldAnchorOf(key)}
	{@const hasHint = copy?.hint !== undefined}
	{@const message = messageOf(key)}
	{@const invalid = message !== undefined}
	{@const errorId = `${id}-error`}
	{#if kind === 'money'}
		{@const parts = labels.moneyParts ?? { amount: 'Amount', currency: 'Currency' }}
		{@const preview = moneyPreview(key)}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{copy?.label ?? labelOf(key)}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<div class="grid grid-cols-[minmax(0,2fr)_minmax(0,1fr)] gap-3">
				<Field>
					<FieldLabel for={id}>{parts.amount}</FieldLabel>
					<Input
						{id}
						inputmode="decimal"
						value={moneyPartOf(key).amount}
						oninput={(event) => setMoneyPart(key, 'amount', event.currentTarget.value)}
						aria-invalid={invalid ? true : undefined}
						aria-describedby={describedBy(key, hasHint)}
					/>
				</Field>
				<Field>
					<FieldLabel for={`${id}-currency`}>{parts.currency}</FieldLabel>
					<Input
						id={`${id}-currency`}
						maxlength={3}
						autocomplete="off"
						value={moneyPartOf(key).currency}
						oninput={(event) => setMoneyPart(key, 'currency', event.currentTarget.value)}
						aria-invalid={invalid ? true : undefined}
					/>
				</Field>
			</div>
			{#if preview !== undefined}
				<FieldDescription>{preview}</FieldDescription>
			{/if}
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</FieldSet>
	{:else if kind === 'checkbox'}
		<Field orientation="horizontal" data-invalid={invalid}>
			<Checkbox
				{id}
				checked={values[key] === true}
				onCheckedChange={(checked) => setValue(key, checked === true)}
				aria-invalid={invalid ? true : undefined}
				aria-describedby={describedBy(key, hasHint)}
			/>
			<FieldLabel for={id} class="min-h-11 sm:min-h-6">{copy?.label ?? labelOf(key)}</FieldLabel>
		</Field>
		{#if hasHint}
			<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
		{/if}
		{#if message !== undefined}
			<FieldError id={errorId}>{message}</FieldError>
		{/if}
	{:else if kind === 'date-input'}
		<DateInput
			{id}
			label={copy?.label ?? labelOf(key)}
			value={textOf(key)}
			onValueChange={(iso) => setText(key, iso)}
			ariaInvalid={invalid}
			describedBy={describedBy(key, hasHint)}
		/>
		{#if message !== undefined}
			<FieldError id={errorId}>{message}</FieldError>
		{/if}
	{:else if kind === 'radio-group'}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{copy?.label ?? labelOf(key)}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<RadioGroup value={textOf(key)} onValueChange={(choice) => setText(key, choice)}>
				{#each choicesOf(field) as choice, index (choice)}
					{@const itemId = index === 0 ? id : `${id}-${index}`}
					<Field orientation="horizontal">
						<RadioGroupItem
							id={itemId}
							value={choice}
							aria-invalid={invalid ? true : undefined}
							aria-describedby={describedBy(key, hasHint)}
						/>
						<FieldLabel for={itemId} class="min-h-11 sm:min-h-6">{choiceTextOf(key, choice)}</FieldLabel>
					</Field>
				{/each}
			</RadioGroup>
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</FieldSet>
	{:else if kind === 'select'}
		<Field data-invalid={invalid}>
			<FieldLabel for={id}>{copy?.label ?? labelOf(key)}</FieldLabel>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<NativeSelect
				{id}
				value={textOf(key)}
				onchange={(event) => setText(key, event.currentTarget.value)}
				aria-invalid={invalid ? true : undefined}
				aria-describedby={describedBy(key, hasHint)}
			>
				<NativeSelectOption value="">{copy?.placeholder ?? `Choose ${(copy?.label ?? labelOf(key)).toLowerCase()}`}</NativeSelectOption>
				{#each choicesOf(field) as choice (choice)}
					<NativeSelectOption value={choice}>{choiceTextOf(key, choice)}</NativeSelectOption>
				{/each}
			</NativeSelect>
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</Field>
	{:else if kind === 'combobox' || kind === 'reference-combobox'}
		<Combobox
			{id}
			label={copy?.label ?? labelOf(key)}
			description={copy?.hint}
			options={kind === 'combobox' ? choiceOptionsOf(field) : referenceOptionsOf(key)}
			value={textOf(key)}
			onValueChange={(next) => setText(key, next)}
			clearable={!field.required}
			error={message ?? null}
			ariaInvalid={invalid}
			placeholder={copy?.placeholder ?? `Choose ${(copy?.label ?? labelOf(key)).toLowerCase()}`}
			searchPlaceholder={`Search ${(copy?.label ?? labelOf(key)).toLowerCase()}`}
		/>
	{:else if kind === 'checkbox-group'}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{copy?.label ?? labelOf(key)}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			{#each choicesOf(field) as choice, index (choice)}
				{@const itemId = index === 0 ? id : `${id}-${index}`}
				<Field orientation="horizontal">
					<Checkbox
						id={itemId}
						checked={arrayOf(key).includes(choice)}
						onCheckedChange={(checked) => toggleChoice(key, choice, checked === true)}
						aria-invalid={invalid ? true : undefined}
						aria-describedby={describedBy(key, hasHint)}
					/>
					<FieldLabel for={itemId} class="min-h-11 sm:min-h-6">{choiceTextOf(key, choice)}</FieldLabel>
				</Field>
			{/each}
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</FieldSet>
	{:else if kind === 'multi-select-combobox'}
		<MultiSelectCombobox
			{id}
			label={copy?.label ?? labelOf(key)}
			description={copy?.hint}
			options={multiOptionsOf(field)}
			values={arrayOf(key)}
			onValuesChange={(next) => setValue(key, next)}
			error={message ?? null}
			ariaInvalid={invalid}
		/>
	{:else}
		<Field data-invalid={invalid}>
			<FieldLabel for={id}>{copy?.label ?? labelOf(key)}</FieldLabel>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<Input
				{id}
				type={inputTypeOf(field)}
				inputmode={inputModeOf(field)}
				value={textOf(key)}
				oninput={(event) => setText(key, event.currentTarget.value)}
				placeholder={copy?.placeholder}
				aria-invalid={invalid ? true : undefined}
				aria-describedby={describedBy(key, hasHint)}
			/>
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</Field>
	{/if}
{/snippet}

{#snippet fieldAt(field: FormField, key: string, depth: number)}
	{#if depth === 0 && controlOf(field) === 'field-group'}
		<FieldSet>
			<FieldLegend>{labels.fields[key]?.label ?? labelOf(key)}</FieldLegend>
			{#if labels.fields[key]?.hint !== undefined}
				<FieldDescription>{labels.fields[key]?.hint}</FieldDescription>
			{/if}
			<Stack gap="group">
				{#each field.fields ?? [] as child (child.name)}
					{@render fieldAt(child, `${key}.${child.name}`, 1)}
				{/each}
			</Stack>
		</FieldSet>
	{:else}
		{@render control(field, key)}
	{/if}
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		description={labels.description}
		backHref={backHref}
		backLabel={labels.back ?? 'Back'}
		state={frameState}
		guardTitle={labels.states.forbidden?.title}
		guardDescription={labels.states.forbidden?.description}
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

				<div data-region="field-groups">
					<fieldset disabled={locked} class="contents">
						<Stack gap="group">
							{#each fields as field (field.name)}
								{@render fieldAt(field, field.name, 0)}
							{/each}
						</Stack>
					</fieldset>
				</div>

				{#if review !== undefined}
					<div data-region="review">
						{@render review()}
					</div>
				{/if}

				<div data-region="actions" class="flex flex-wrap items-center gap-3">
					<Button type="submit" disabled={locked} data-command={contract.form.command} aria-busy={locked}>
						{locked ? labels.submitting : labels.submit}
					</Button>
					{#each commands as command (command.id)}
						<Button
							variant="outline"
							href={command.href}
							type={command.href === undefined ? 'button' : undefined}
							onclick={command.onclick}
							data-command={command.id}>{command.label}</Button
						>
					{/each}
				</div>
			</Stack>
		</form>
	</PageFrame>

	<ConfirmDialog
		bind:open={leaveOpen}
		title={labels.leave.title}
		description={labels.leave.description}
		confirmLabel={labels.leave.leave}
		cancelLabel={labels.leave.stay}
		variant="destructive"
		onConfirm={leave}
	/>
</div>
