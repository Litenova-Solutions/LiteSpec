<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { FileUploadHooks, FileUploadLabels } from './FileUpload.svelte';
	import type { LineItemsEditorLabels } from './LineItemsEditor.svelte';
	import type { UploadedFile } from './file-upload-helpers.js';
	import type { DateTimeInputLabels, DateTimeZoneOption } from './DateTimeInput.svelte';
	import type { MomentPattern, MoneyPattern } from './value-format.js';
	import type { FormField, FormValues } from './template-helpers.js';
	import type { FullAutoFill } from 'svelte/elements';

	export interface FormFieldLabels {
		label: string;
		hint?: string;
		placeholder?: string;
		// Text by choice value, for a choice field.
		choices?: Record<string, string>;
	}

	// The labels of each field, keyed by field name. A nested field is keyed by its path, such as address.city.
	export type FormFieldsLabels = Record<string, FormFieldLabels>;

	export interface FormEntryFormats {
		money: MoneyPattern;
		// The moment pattern of the entry point, which shows the instant of a date-time field. Defaults to a-time-with-the-zone-on-every-value.
		moment?: MomentPattern | undefined;
	}

	export interface FormFieldsMoneyParts {
		amount: string;
		currency: string;
	}

	// Marks the route adds to a field. They are drawing data, never contract facts: a secret text field
	// draws as a password with a reveal toggle, and autocomplete is the autocomplete value of its input.
	export interface FormFieldMarks {
		secret?: boolean;
		autocomplete?: FullAutoFill;
	}

	// The accessible names of the reveal toggle of each secret field.
	export interface FormFieldsRevealLabels {
		show: string;
		hide: string;
	}

	// The route's upload of a file field. Without one, the field draws as a text input.
	export interface FormFieldUpload {
		upload: (file: File, hooks: FileUploadHooks) => Promise<UploadedFile>;
		labels: FileUploadLabels;
		locale?: string | undefined;
		onOpen?: ((file: UploadedFile) => void) | undefined;
	}

	// The route's line configuration of a list of objects. Without one, the list draws as a text input.
	export interface FormFieldLineItems {
		currency: string;
		labels: Omit<LineItemsEditorLabels, 'columns'>;
		balance?: { debit: string; credit: string } | undefined;
		totalColumn?: string | undefined;
		minRows?: number | undefined;
		maxRows?: number | undefined;
		reorderable?: boolean | undefined;
		locale?: string | undefined;
		// The words of the review fact of the list. Without them the review shows no fact for it.
		review?: { count: (lines: number) => string; total: string } | undefined;
	}

	// The route's configuration of a date-time field: the zones it lists, the zone it starts in and its words.
	// Without one, a date-time field draws as a text input of the local date and time.
	export interface DateTimeFieldConfig {
		zones: readonly DateTimeZoneOption[];
		// The id of the zone the field starts in. Defaults to the first zone.
		zone?: string | undefined;
		hourCycle?: 12 | 24 | undefined;
		locale?: string | undefined;
		labels: DateTimeInputLabels;
	}
</script>

<script lang="ts">
	import {
		Field,
		FieldDescription,
		FieldError,
		FieldLabel,
		FieldLegend,
		FieldSet
	} from '#lib/components/ui/field/index.js';
	import { Checkbox } from '#lib/components/ui/checkbox/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Switch } from '#lib/components/ui/switch/index.js';
	import EyeIcon from '@lucide/svelte/icons/eye';
	import EyeOffIcon from '@lucide/svelte/icons/eye-off';
	import { NativeSelect, NativeSelectOption } from '#lib/components/ui/native-select/index.js';
	import { RadioGroup, RadioGroupItem } from '#lib/components/ui/radio-group/index.js';
	import Combobox from './Combobox.svelte';
	import DateInput from './DateInput.svelte';
	import DateTimeInput from './DateTimeInput.svelte';
	import FileUpload from './FileUpload.svelte';
	import LineItemsEditor from './LineItemsEditor.svelte';
	import MultiSelectCombobox, { type MultiSelectOption } from './MultiSelectCombobox.svelte';
	import Stack from './Stack.svelte';
	import type { LineItemColumn } from './line-items-helpers.js';
	import {
		choiceLabelOf,
		controlOf,
		drawnFieldsOf,
		fieldAnchorOf,
		fieldDefinitionOf,
		fileValueOf,
		inputModeOf,
		inputTypeOf,
		labelFor,
		lineColumnsOf,
		lineErrorsOf,
		linesValueOf,
		listValueOf,
		moneyFromDraft,
		moneyPartsOf,
		moneyPreviewOf,
		textValueOf,
		toggledChoicesOf,
		uploadRulesOf,
		type FormValue,
		type MoneyDraft
	} from './template-helpers.js';

	let {
		fields,
		values = $bindable({}),
		errors = {},
		labels = {},
		options = {},
		uploads = {},
		lineItems = {},
		dateTimes = {},
		entryFormats,
		locale = undefined,
		moneyParts = { amount: 'Amount', currency: 'Currency' },
		revealLabels = { show: 'Show', hide: 'Hide' },
		disabled = false,
		idPrefix = 'field-',
		booleanControl = 'checkbox',
		class: className = undefined
	}: {
		// One caller input each, in record order.
		fields: readonly (FormField & FormFieldMarks)[];
		values?: FormValues;
		// The message of each field that has one, by field name.
		errors?: Record<string, string>;
		labels?: FormFieldsLabels;
		// The options of each reference field, by field name.
		options?: Record<string, readonly ComboboxOption[]>;
		// The upload of each file field, by field name. A file field with none draws as a text input.
		uploads?: Record<string, FormFieldUpload>;
		// The line configuration of each list of objects, by field name. A list with none draws as a text input.
		lineItems?: Record<string, FormFieldLineItems>;
		// The configuration of each date-time field, by field name. A date-time field with none draws as a text input.
		dateTimes?: Record<string, DateTimeFieldConfig>;
		entryFormats: FormEntryFormats;
		// Locale of the date fields, passed to each date input. Without one, the date input uses the runtime locale.
		locale?: string | undefined;
		// The text of the two parts of a money field.
		moneyParts?: FormFieldsMoneyParts;
		// The accessible names of the reveal toggle. Required when a field is secret; defaults to Show and Hide.
		revealLabels?: FormFieldsRevealLabels;
		disabled?: boolean;
		// The prefix of each control id. Two forms on one page pass different prefixes.
		idPrefix?: string;
		// A boolean draws as a checkbox in a submit form, and as a switch that applies at once in a settings section.
		booleanControl?: 'checkbox' | 'switch';
		class?: string | undefined;
	} = $props();

	// A route-bound field is never drawn: the route supplies its value, so it has no control here.
	const drawn = $derived(drawnFieldsOf(fields));

	// Money is held as two parts while the user types, and becomes one Money value once both are filled.
	let moneyDrafts = $state<Record<string, MoneyDraft>>({});

	function moneyPartOf(key: string): MoneyDraft {
		return moneyDrafts[key] ?? moneyPartsOf(values[key]);
	}

	function setMoneyPart(key: string, part: 'amount' | 'currency', text: string): void {
		const next = { ...moneyPartOf(key), [part]: text };
		moneyDrafts = { ...moneyDrafts, [key]: next };
		values[key] = moneyFromDraft(next);
	}

	// A secret field shows its text only while its own reveal toggle is pressed.
	let revealed = $state<Record<string, boolean>>({});

	function toggleReveal(key: string): void {
		revealed = { ...revealed, [key]: !revealed[key] };
	}

	function toggleChoice(key: string, choice: string, checked: boolean): void {
		const field = fieldDefinitionOf(fields, key);
		values[key] = toggledChoicesOf(field.choices ?? [], listValueOf(values[key]), choice, checked);
	}

	function setText(key: string, text: string): void {
		values[key] = text;
	}

	function setValue(key: string, value: FormValue): void {
		values[key] = value;
	}

	// The instant each date-time field last held as the item bound it. A wall time that does not resolve keeps that instant here,
	// so the item's bound value does not change while the user corrects the time.
	let heldInstants = $state<Record<string, string | null>>({});
	let unresolved = $state<Record<string, boolean>>({});
	let zones = $state<Record<string, string>>({});
	const momentPattern = $derived<MomentPattern>(entryFormats.moment ?? 'a-time-with-the-zone-on-every-value');

	// The instant the draft holds: a non-empty text, otherwise null.
	function instantTextOf(key: string): string | null {
		const value = values[key];
		return typeof value === 'string' && value !== '' ? value : null;
	}

	function heldInstantOf(key: string): string | null {
		return key in heldInstants ? (heldInstants[key] ?? null) : instantTextOf(key);
	}

	// The value the item shows: the instant it holds, or the last instant while the wall time does not resolve.
	function shownInstantOf(key: string): string | null {
		return unresolved[key] === true ? heldInstantOf(key) : instantTextOf(key);
	}

	function zoneOf(key: string, config: DateTimeFieldConfig): string {
		return zones[key] ?? config.zone ?? config.zones[0]?.id ?? '';
	}

	// The item binds an instant, or null when the wall time is incomplete. The draft holds the instant, '' when empty, or null
	// while the wall time does not resolve, so a form refuses it.
	function setDateTime(key: string, instant: string | null): void {
		heldInstants = { ...heldInstants, [key]: instant };
		values[key] = unresolved[key] === true ? null : (instant ?? '');
	}

	// The item marks its wall time as not resolving (a gap, an overlap not yet chosen, or an invalid part), or as resolving again.
	function setUnresolved(key: string, bad: boolean): void {
		if (!(key in heldInstants)) heldInstants = { ...heldInstants, [key]: instantTextOf(key) };
		unresolved = { ...unresolved, [key]: bad };
		values[key] = bad ? null : (heldInstantOf(key) ?? '');
	}

	function describedBy(key: string, hasHint: boolean): string | undefined {
		const id = fieldAnchorOf(key, idPrefix);
		const parts = [hasHint ? `${id}-hint` : undefined, errors[key] !== undefined ? `${id}-error` : undefined];
		return parts.filter((part) => part !== undefined).join(' ') || undefined;
	}

	// A reference whose options the route does not supply has nothing to choose from, so it is a typed identifier.
	function drawnControlOf(field: FormField, key: string) {
		const control = controlOf(field);
		return control === 'reference-combobox' && options[key] === undefined ? 'input' : control;
	}

	function referenceOptionsOf(key: string): ComboboxOption[] {
		return [...(options[key] ?? [])];
	}

	function choiceOptionsOf(field: FormField): ComboboxOption[] {
		return (field.choices ?? []).map((choice) => ({
			value: choice,
			label: choiceLabelOf(labels[field.name]?.choices, choice)
		}));
	}

	function multiOptionsOf(field: FormField): MultiSelectOption[] {
		return (field.choices ?? []).map((choice) => ({
			value: choice,
			label: choiceLabelOf(labels[field.name]?.choices, choice)
		}));
	}

	// Whether a field label already names a money part as a whole word, such as "VAT Amount" naming the amount part.
	// The part label then draws screen-reader only, so the input keeps its label without repeating the word under the legend.
	function namesPartAsWord(labelText: string, part: string): boolean {
		if (part.trim() === '') return false;
		const escaped = part.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
		return new RegExp(`(?<![\\p{L}\\p{N}])${escaped}(?![\\p{L}\\p{N}])`, 'iu').test(labelText);
	}

	// The header of each column is the form's own label for the column's path, such as expenses.amount.
	function columnLabelsOf(key: string, columns: readonly LineItemColumn[]): Record<string, string> {
		return Object.fromEntries(
			columns.map((column): [string, string] => {
				const path = `${key}.${column.name}`;
				return [column.name, labelFor(path, labels[path]?.label)];
			})
		);
	}
</script>

{#snippet textInput(field: FormField & FormFieldMarks, key: string, id: string, placeholder: string | undefined, invalid: boolean, describedBy: string | undefined, className: string | undefined)}
	<Input
		{id}
		type={field.secret === true && revealed[key] !== true ? 'password' : inputTypeOf(field)}
		inputmode={inputModeOf(field)}
		autocomplete={field.autocomplete}
		value={textValueOf(values[key])}
		oninput={(event) => setText(key, event.currentTarget.value)}
		{placeholder}
		class={className}
		aria-invalid={invalid ? true : undefined}
		aria-describedby={describedBy}
	/>
{/snippet}

{#snippet control(field: FormField & FormFieldMarks, key: string)}
	{@const kind = drawnControlOf(field, key)}
	{@const copy = labels[key]}
	{@const id = fieldAnchorOf(key, idPrefix)}
	{@const hasHint = copy?.hint !== undefined}
	{@const message = errors[key]}
	{@const invalid = message !== undefined}
	{@const errorId = `${id}-error`}
	{@const choices = field.choices ?? []}
	{@const label = labelFor(key, copy?.label)}
	{@const upload = uploads[key]}
	{@const lineConfig = lineItems[key]}
	{@const dateTime = dateTimes[key]}
	{#if kind === 'money'}
		{@const preview = moneyPreviewOf(values[key], entryFormats.money)}
		{@const amountLabelRedundant = namesPartAsWord(label, moneyParts.amount)}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{label}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<div class="grid grid-cols-[minmax(0,2fr)_minmax(0,1fr)] gap-3">
				<Field>
					<FieldLabel for={id} class={amountLabelRedundant ? 'sr-only' : ''}>{moneyParts.amount}</FieldLabel>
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
					<FieldLabel for={`${id}-currency`}>{moneyParts.currency}</FieldLabel>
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
	{:else if kind === 'file-upload' && upload !== undefined}
		<FileUpload
			bind:value={() => fileValueOf(values[key]), (next) => setValue(key, next)}
			rules={uploadRulesOf(field)}
			upload={upload.upload}
			{label}
			description={copy?.hint}
			error={message}
			required={field.required}
			locale={upload.locale}
			labels={upload.labels}
			onOpen={upload.onOpen}
		/>
	{:else if kind === 'line-items' && lineConfig !== undefined && field.item?.kind === 'object'}
		{@const columns = lineColumnsOf(field)}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{label}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<div id={id} class="min-w-0">
				<LineItemsEditor
					{columns}
					id={id}
					bind:rows={() => linesValueOf(values[key]), (next) => setValue(key, next)}
					currency={lineConfig.currency}
					balance={lineConfig.balance}
					totalColumn={lineConfig.totalColumn}
					minRows={lineConfig.minRows}
					maxRows={lineConfig.maxRows}
					reorderable={lineConfig.reorderable}
					locale={lineConfig.locale}
					labels={{ ...lineConfig.labels, columns: columnLabelsOf(key, columns) }}
					errors={lineErrorsOf(errors, key)}
				/>
			</div>
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</FieldSet>
	{:else if kind === 'checkbox'}
		<Field orientation="horizontal" data-invalid={invalid}>
			{#if booleanControl === 'switch'}
				<Switch
					{id}
					checked={values[key] === true}
					onCheckedChange={(checked) => setValue(key, checked === true)}
					aria-invalid={invalid ? true : undefined}
					aria-describedby={describedBy(key, hasHint)}
				/>
			{:else}
				<Checkbox
					{id}
					checked={values[key] === true}
					onCheckedChange={(checked) => setValue(key, checked === true)}
					aria-invalid={invalid ? true : undefined}
					aria-describedby={describedBy(key, hasHint)}
				/>
			{/if}
			<FieldLabel for={id} class="min-h-11 sm:min-h-6">{label}</FieldLabel>
		</Field>
		{#if hasHint}
			<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
		{/if}
		{#if message !== undefined}
			<FieldError id={errorId}>{message}</FieldError>
		{/if}
	{:else if kind === 'date-time' && dateTime !== undefined}
		<div id={id} class="min-w-0">
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<DateTimeInput
				id={`${id}-when`}
				{label}
				bind:value={() => shownInstantOf(key), (next) => setDateTime(key, next)}
				bind:zone={() => zoneOf(key, dateTime), (next) => (zones = { ...zones, [key]: next })}
				bind:invalid={() => unresolved[key] === true, (next) => setUnresolved(key, next)}
				zones={dateTime.zones}
				labels={dateTime.labels}
				entryFormats={{ moment: momentPattern }}
				hour12={dateTime.hourCycle === 12}
				locale={dateTime.locale}
				error={message}
			/>
		</div>
	{:else if kind === 'date-input'}
		<DateInput
			{id}
			{label}
			{locale}
			value={textValueOf(values[key])}
			onValueChange={(iso) => setText(key, iso)}
			ariaInvalid={invalid}
			describedBy={describedBy(key, hasHint)}
		/>
		{#if message !== undefined}
			<FieldError id={errorId}>{message}</FieldError>
		{/if}
	{:else if kind === 'radio-group'}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{label}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<RadioGroup value={textValueOf(values[key])} onValueChange={(choice) => setText(key, choice)}>
				{#each choices as choice, index (choice)}
					{@const itemId = index === 0 ? id : `${id}-${index}`}
					<Field orientation="horizontal">
						<RadioGroupItem
							id={itemId}
							value={choice}
							aria-invalid={invalid ? true : undefined}
							aria-describedby={describedBy(key, hasHint)}
						/>
						<FieldLabel for={itemId} class="min-h-11 sm:min-h-6">{choiceLabelOf(copy?.choices, choice)}</FieldLabel>
					</Field>
				{/each}
			</RadioGroup>
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</FieldSet>
	{:else if kind === 'select'}
		<Field data-invalid={invalid}>
			<FieldLabel for={id}>{label}</FieldLabel>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			<NativeSelect
				{id}
				value={textValueOf(values[key])}
				onchange={(event) => setText(key, event.currentTarget.value)}
				aria-invalid={invalid ? true : undefined}
				aria-describedby={describedBy(key, hasHint)}
			>
				<NativeSelectOption value="">{copy?.placeholder ?? `Choose ${label.toLowerCase()}`}</NativeSelectOption>
				{#each choices as choice (choice)}
					<NativeSelectOption value={choice}>{choiceLabelOf(copy?.choices, choice)}</NativeSelectOption>
				{/each}
			</NativeSelect>
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</Field>
	{:else if kind === 'combobox' || kind === 'reference-combobox'}
		<Combobox
			{id}
			{label}
			description={copy?.hint}
			options={kind === 'combobox' ? choiceOptionsOf(field) : referenceOptionsOf(key)}
			value={textValueOf(values[key])}
			onValueChange={(next) => setText(key, next)}
			clearable={!field.required}
			error={message ?? null}
			ariaInvalid={invalid}
			placeholder={copy?.placeholder ?? `Choose ${label.toLowerCase()}`}
			searchPlaceholder={`Search ${label.toLowerCase()}`}
		/>
	{:else if kind === 'checkbox-group'}
		<FieldSet data-invalid={invalid}>
			<FieldLegend variant="label">{label}</FieldLegend>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			{#each choices as choice, index (choice)}
				{@const itemId = index === 0 ? id : `${id}-${index}`}
				<Field orientation="horizontal">
					<Checkbox
						id={itemId}
						checked={listValueOf(values[key]).includes(choice)}
						onCheckedChange={(checked) => toggleChoice(key, choice, checked === true)}
						aria-invalid={invalid ? true : undefined}
						aria-describedby={describedBy(key, hasHint)}
					/>
					<FieldLabel for={itemId} class="min-h-11 sm:min-h-6">{choiceLabelOf(copy?.choices, choice)}</FieldLabel>
				</Field>
			{/each}
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</FieldSet>
	{:else if kind === 'multi-select-combobox'}
		<MultiSelectCombobox
			{id}
			{label}
			description={copy?.hint}
			options={multiOptionsOf(field)}
			values={listValueOf(values[key])}
			onValuesChange={(next) => setValue(key, next)}
			error={message ?? null}
			ariaInvalid={invalid}
		/>
	{:else}
		{@const marked = field.secret === true || field.autocomplete !== undefined}
		<Field data-invalid={invalid}>
			<FieldLabel for={id}>{label}</FieldLabel>
			{#if hasHint}
				<FieldDescription id={`${id}-hint`}>{copy?.hint}</FieldDescription>
			{/if}
			{#if marked}
				<div class="flex min-w-0 gap-2">
					{@render textInput(field, key, id, copy?.placeholder, invalid, describedBy(key, hasHint), 'min-w-0 flex-1')}
					{#if field.secret === true}
						<Button
							variant="outline"
							size="icon-sm"
							class="shrink-0"
							aria-label={revealed[key] === true ? revealLabels.hide : revealLabels.show}
							aria-pressed={revealed[key] === true}
							onclick={() => toggleReveal(key)}
						>
							{#if revealed[key] === true}
								<EyeOffIcon class="size-4" aria-hidden="true" />
							{:else}
								<EyeIcon class="size-4" aria-hidden="true" />
							{/if}
						</Button>
					{/if}
				</div>
			{:else}
				{@render textInput(field, key, id, copy?.placeholder, invalid, describedBy(key, hasHint), undefined)}
			{/if}
			{#if message !== undefined}
				<FieldError id={errorId}>{message}</FieldError>
			{/if}
		</Field>
	{/if}
{/snippet}

{#snippet fieldAt(field: FormField & FormFieldMarks, key: string, depth: number)}
	{#if depth === 0 && controlOf(field) === 'field-group'}
		<FieldSet>
			<FieldLegend>{labelFor(key, labels[key]?.label)}</FieldLegend>
			{#if labels[key]?.hint !== undefined}
				<FieldDescription>{labels[key]?.hint}</FieldDescription>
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

{#if drawn.length > 0}
	<fieldset {disabled} class="contents">
		<Stack gap="group" class={className}>
			{#each drawn as field (field.name)}
				{@render fieldAt(field, field.name, 0)}
			{/each}
		</Stack>
	</fieldset>
{/if}
