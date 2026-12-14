<script lang="ts">
	import type { CalendarDate, DateValue } from '@internationalized/date';
	import {
		calendarSelectionIso,
		dateFormatPattern,
		formatTypedDate,
		isWithinBounds,
		localeIsDayFirst,
		parseIsoDate,
		parseTypedDate,
		stepTypedDate,
		typedValueState
	} from './date-input-helpers.js';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import { Calendar } from '#lib/components/ui/calendar/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import {
		Field,
		FieldDescription,
		FieldError,
		FieldLabel
	} from '#lib/components/ui/field/index.js';
	import CalendarDaysIcon from '@lucide/svelte/icons/calendar-days';
	import XIcon from '@lucide/svelte/icons/x';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(''),
		label,
		locale,
		minValue,
		maxValue,
		defaultMonthIso,
		placeholder,
		showHint = true,
		invalidLabel,
		showCalendarTrigger = true,
		calendarLabel = 'Open calendar',
		clearable = false,
		clearLabel = 'Clear date',
		disabled = false,
		readonly = false,
		id,
		ariaLabel,
		describedBy,
		name,
		ariaInvalid = false,
		error = null,
		onValueChange,
		onInvalidChange,
		class: className
	}: {
		value?: string;
		label?: string;
		locale?: string;
		minValue?: string;
		maxValue?: string;
		defaultMonthIso?: string;
		placeholder?: string;
		showHint?: boolean;
		invalidLabel?: string;
		// A specific validation message from the caller, shown in the field error when set. It takes precedence over invalidLabel.
		error?: string | null;
		showCalendarTrigger?: boolean;
		calendarLabel?: string;
		clearable?: boolean;
		clearLabel?: string;
		disabled?: boolean;
		readonly?: boolean;
		id?: string;
		ariaLabel?: string;
		describedBy?: string;
		name?: string;
		ariaInvalid?: boolean;
		onValueChange?: (iso: string) => void;
		onInvalidChange?: (invalid: boolean) => void;
		class?: string;
	} = $props();

	const generatedId = $props.id();
	const inputId = $derived(id ?? generatedId);
	const hintId = $derived(`${inputId}-hint`);
	const errorId = $derived(`${inputId}-error`);

	let open = $state(false);
	let inputRef = $state<HTMLInputElement | null>(null);
	let editing = $state(false);
	let draft = $state('');
	let invalid = $state(false);

	const dayFirst = $derived(localeIsDayFirst(locale));
	const pattern = $derived(dateFormatPattern(locale));
	const selected = $derived(parseTypedDate(value, dayFirst));
	const minDate = $derived(parseIsoDate(minValue));
	const maxDate = $derived(parseIsoDate(maxValue));
	const defaultMonth = $derived(parseIsoDate(defaultMonthIso));
	const draftDate = $derived(parseTypedDate(draft, dayFirst));
	const calendarPlaceholder = $derived(draftDate ?? selected ?? defaultMonth);
	// A value set from outside that is not a date, or lies outside the bounds, is invalid.
	const valueState = $derived(typedValueState(value, dayFirst, minDate, maxDate));
	const displayFromValue = $derived(
		selected === undefined ? value : formatTypedDate(selected, locale, dayFirst)
	);
	const shownText = $derived(editing || invalid ? draft : displayFromValue);
	const hasSpecificError = $derived(error !== null && error !== undefined && error !== '');
	const effectiveInvalid = $derived(ariaInvalid || invalid || valueState === 'invalid' || hasSpecificError);
	// A consumer's ariaInvalid shows its own error text only when invalidLabel is set; the range
	// passes ariaInvalid without it so its one error text is not repeated on each edge.
	const showError = $derived(
		hasSpecificError || invalid || valueState === 'invalid' || (ariaInvalid && invalidLabel !== undefined)
	);
	const showClear = $derived(
		clearable && !disabled && !readonly && (value !== '' || shownText !== '')
	);
	const hintText = $derived(
		showCalendarTrigger
			? `Format ${pattern}, or YYYY-MM-DD. Use the calendar to pick a date.`
			: `Format ${pattern}, or YYYY-MM-DD.`
	);
	const errorText = $derived(
		hasSpecificError
			? (error ?? '')
			: (invalidLabel ?? `Enter a real date in the format ${pattern} within the allowed dates.`)
	);
	const describedByIds = $derived(
		[describedBy, showHint ? hintId : undefined, showError ? errorId : undefined]
			.filter((part) => part !== undefined && part !== '')
			.join(' ')
	);

	function applyIso(iso: string): void {
		if (iso !== value) {
			value = iso;
			onValueChange?.(iso);
		}
		invalid = false;
		onInvalidChange?.(false);
	}

	function applyDate(date: CalendarDate): void {
		draft = formatTypedDate(date, locale, dayFirst);
		applyIso(date.toString());
	}

	function commitDraft(): void {
		const trimmed = draft.trim();
		if (trimmed === '') {
			draft = '';
			applyIso('');
			return;
		}
		const parsed = parseTypedDate(trimmed, dayFirst);
		if (parsed !== undefined && isWithinBounds(parsed, minDate, maxDate)) {
			applyDate(parsed);
		} else {
			invalid = true;
			onInvalidChange?.(true);
		}
	}

	function handleClear(): void {
		draft = '';
		applyIso('');
		inputRef?.focus();
	}

	function handleSelect(next: DateValue | undefined): void {
		const picked = parseIsoDate(calendarSelectionIso(next));
		if (picked === undefined) return;
		applyDate(picked);
		open = false;
		inputRef?.focus();
	}

	function stepDay(days: number): boolean {
		const stepped = stepTypedDate(draftDate ?? selected, days, minDate, maxDate);
		if (stepped === undefined) return false;
		applyDate(stepped);
		return true;
	}

	function handleKeydown(event: KeyboardEvent): void {
		if (disabled || readonly) return;
		if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
		if (event.key === 'ArrowUp' || event.key === 'ArrowDown') {
			if (stepDay(event.key === 'ArrowUp' ? 1 : -1)) {
				event.preventDefault();
			}
			return;
		}
		if (event.key === 'Enter') {
			event.preventDefault();
			commitDraft();
		}
	}

	function handleFocus(): void {
		editing = true;
		draft = shownText;
	}

	function handleBlur(): void {
		editing = false;
		if (disabled || readonly) return;
		commitDraft();
	}
</script>

<Field data-invalid={effectiveInvalid} class={cn('min-w-0', className)}>
	{#if label !== undefined}
		<FieldLabel for={inputId}>{label}</FieldLabel>
	{/if}
	<div
		class={cn(
			'flex h-11 w-full min-w-0 items-center rounded-md border border-input bg-background pe-1 transition-colors focus-within:border-ring focus-within:ring-2 focus-within:ring-ring md:h-9',
			effectiveInvalid && 'border-destructive'
		)}
	>
		<Input
			bind:ref={inputRef}
			type="text"
			id={inputId}
			value={shownText}
			{placeholder}
			{disabled}
			{readonly}
			aria-invalid={effectiveInvalid}
			aria-label={ariaLabel}
			aria-describedby={describedByIds === '' ? undefined : describedByIds}
			autocomplete="off"
			spellcheck={false}
			class="h-full min-w-0 flex-1 rounded-none border-0 bg-transparent px-2.5 text-base md:text-sm focus-visible:border-0 focus-visible:ring-0 aria-invalid:border-transparent aria-invalid:ring-0 dark:bg-transparent"
			onfocus={handleFocus}
			onblur={handleBlur}
			onkeydown={handleKeydown}
			oninput={(event) => {
				draft = event.currentTarget.value;
				invalid = false;
			}}
		/>
		{#if showClear}
			<Button
				variant="ghost"
				size="icon-sm"
				aria-label={clearLabel}
				title={clearLabel}
				onclick={handleClear}
				class="size-11 shrink-0 text-muted-foreground hover:text-foreground md:size-8"
			>
				<XIcon class="size-4" aria-hidden="true" />
			</Button>
		{/if}
		{#if showCalendarTrigger}
			<Popover.Root bind:open>
				<Popover.Trigger>
					{#snippet child({ props })}
						<Button
							{...props}
							variant="ghost"
							size="icon-sm"
							aria-label={calendarLabel}
							aria-haspopup="dialog"
							title={calendarLabel}
							disabled={disabled || readonly}
							class="size-11 shrink-0 text-muted-foreground hover:text-foreground md:size-8"
						>
							<CalendarDaysIcon class="size-4" aria-hidden="true" />
						</Button>
					{/snippet}
				</Popover.Trigger>
				<Popover.Content class="w-auto max-w-[calc(100vw-2rem)] p-0" align="start">
					<Calendar
						type="single"
						value={selected}
						placeholder={calendarPlaceholder}
						minValue={minDate}
						maxValue={maxDate}
						preventDeselect={true}
						{locale}
						{disabled}
						onValueChange={handleSelect}
					/>
				</Popover.Content>
			</Popover.Root>
		{/if}
	</div>
	{#if showHint}
		<FieldDescription id={hintId}>{hintText}</FieldDescription>
	{/if}
	{#if showError}
		<FieldError id={errorId}>{errorText}</FieldError>
	{/if}
	{#if name !== undefined}
		<input type="hidden" {name} value={value} />
	{/if}
</Field>
