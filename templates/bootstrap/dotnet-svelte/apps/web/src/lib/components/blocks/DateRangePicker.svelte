<script lang="ts" module>
	export interface DateRangeValue {
		start: string;
		end: string;
	}

	export interface DateRangePreset {
		id: string;
		label: string;
		start: string;
		end: string;
	}
</script>

<script lang="ts">
	import { parseDate, type DateValue } from '@internationalized/date';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import { RangeCalendar } from '#lib/components/ui/range-calendar/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import {
		Field,
		FieldDescription,
		FieldError,
		FieldLabel
	} from '#lib/components/ui/field/index.js';
	import CalendarDaysIcon from '@lucide/svelte/icons/calendar-days';
	import XIcon from '@lucide/svelte/icons/x';
	import { cn } from '#lib/utils.js';
	import DateInput from './DateInput.svelte';
	import { dateFormatPattern, orderRange } from './date-input-helpers.js';

	let {
		value = $bindable<DateRangeValue>({ start: '', end: '' }),
		label,
		presets,
		startLabel = 'Start date',
		endLabel = 'End date',
		placeholder,
		locale,
		minValue,
		maxValue,
		clearable = true,
		clearLabel = 'Clear date range',
		calendarLabel = 'Open calendar',
		rangeErrorLabel = 'The end date is before the start date.',
		invalidLabel = 'Enter a valid date range.',
		applyLabel = 'Apply',
		cancelLabel = 'Cancel',
		presetsLabel = 'Quick ranges',
		disabled = false,
		id,
		ariaInvalid = false,
		error = null,
		onValueChange,
		class: className
	}: {
		value?: DateRangeValue;
		label: string;
		presets?: readonly DateRangePreset[];
		startLabel?: string;
		endLabel?: string;
		placeholder?: string;
		locale?: string;
		minValue?: string;
		maxValue?: string;
		clearable?: boolean;
		clearLabel?: string;
		calendarLabel?: string;
		rangeErrorLabel?: string;
		invalidLabel?: string;
		applyLabel?: string;
		cancelLabel?: string;
		presetsLabel?: string;
		disabled?: boolean;
		id?: string;
		ariaInvalid?: boolean;
		// A specific validation message from the caller, shown in the one range error when set. It takes precedence over rangeErrorLabel and invalidLabel.
		error?: string | null;
		onValueChange?: (range: DateRangeValue) => void;
		class?: string;
	} = $props();

	interface CalendarRange {
		start: DateValue | undefined;
		end: DateValue | undefined;
	}

	const uid = $props.id();
	const labelId = `${uid}-label`;
	const hintId = `${uid}-hint`;
	const rangeErrorId = `${uid}-range-error`;
	const presetsHeadingId = `${uid}-presets`;
	const statusId = `${uid}-status`;

	let open = $state(false);
	let triggerRef = $state<HTMLElement | null>(null);
	let panelEl = $state<HTMLDivElement | null>(null);
	let panelWidth = $state(0);
	let draft = $state<DateRangeValue>({ start: value.start, end: value.end });
	let announcement = $state('');

	$effect(() => {
		if (!panelEl) return;
		const observer = new ResizeObserver((entries) => {
			const width = entries[0]?.contentRect.width;
			if (width !== undefined) panelWidth = width;
		});
		observer.observe(panelEl);
		return () => observer.disconnect();
	});

	const hasPresets = $derived(presets !== undefined && presets.length > 0);
	const twoMonthMinWidth = $derived(hasPresets ? 780 : 600);
	const numberOfMonths = $derived(panelWidth >= twoMonthMinWidth ? 2 : 1);
	const pattern = $derived(dateFormatPattern(locale));
	const hintText = $derived(`Format ${pattern}, or YYYY-MM-DD. Use the calendar for a range.`);

	function toDateValue(iso: string | undefined): DateValue | undefined {
		if (iso === undefined || iso === '') return undefined;
		try {
			return parseDate(iso);
		} catch {
			return undefined;
		}
	}

	function formatDate(iso: string): string {
		const date = toDateValue(iso);
		if (date == null) return '';
		return new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' }).format(
			date.toDate('UTC')
		);
	}

	const minDate = $derived(toDateValue(minValue));
	const maxDate = $derived(toDateValue(maxValue));

	const calendarValue = $derived<CalendarRange>({
		start: toDateValue(draft.start),
		end: toDateValue(draft.end)
	});

	const calendarPlaceholder = $derived(
		toDateValue(draft.start) ??
			toDateValue(draft.end) ??
			toDateValue(value.start) ??
			toDateValue(value.end) ??
			minDate
	);

	// ISO dates compare in calendar order, so a reversed pair is an end before its start.
	const rangeInvalid = $derived(value.start !== '' && value.end !== '' && value.end < value.start);
	const hasSpecificError = $derived(error !== null && error !== undefined && error !== '');
	const effectiveInvalid = $derived(ariaInvalid || rangeInvalid || hasSpecificError);
	const rangeErrorText = $derived(
		hasSpecificError ? (error ?? '') : rangeInvalid ? rangeErrorLabel : invalidLabel
	);
	const edgeDescribedBy = $derived(
		[hintId, effectiveInvalid ? rangeErrorId : undefined].filter((part) => part !== undefined).join(' ')
	);
	const showClear = $derived(clearable && !disabled && (value.start !== '' || value.end !== ''));
	const draftIsEmpty = $derived(draft.start === '' && draft.end === '');

	function commitEdge(edge: 'start' | 'end', iso: string): void {
		const next: DateRangeValue =
			edge === 'start' ? { start: iso, end: value.end } : { start: value.start, end: iso };
		value = next;
		onValueChange?.(next);
	}

	function setDraft(start: string, end: string): void {
		const ordered = orderRange(start, end);
		draft = { start: ordered.start, end: ordered.end };
		if (ordered.swapped) announcement = 'Start date updated';
	}

	function handleCalendarChange(range: CalendarRange): void {
		setDraft(range.start?.toString() ?? '', range.end?.toString() ?? '');
	}

	function handleOpenChange(next: boolean): void {
		draft = { start: value.start, end: value.end };
		open = next;
	}

	function handlePreset(preset: DateRangePreset): void {
		setDraft(preset.start, preset.end);
	}

	function isPresetActive(preset: DateRangePreset): boolean {
		return preset.start !== '' && draft.start === preset.start && draft.end === preset.end;
	}

	function isPresetDisabled(preset: DateRangePreset): boolean {
		if (minValue !== undefined && minValue !== '' && preset.end !== '' && preset.end < minValue) {
			return true;
		}
		if (maxValue !== undefined && maxValue !== '' && preset.start !== '' && preset.start > maxValue) {
			return true;
		}
		return false;
	}

	function handleApply(): void {
		const committed: DateRangeValue = { start: draft.start, end: draft.end };
		value = committed;
		onValueChange?.(committed);
		open = false;
		triggerRef?.focus();
	}

	function handleCancel(): void {
		draft = { start: value.start, end: value.end };
		open = false;
		triggerRef?.focus();
	}

	function handleDraftClear(): void {
		draft = { start: '', end: '' };
	}

	function handleClear(): void {
		const cleared: DateRangeValue = { start: '', end: '' };
		value = cleared;
		draft = { start: '', end: '' };
		onValueChange?.(cleared);
		triggerRef?.focus();
	}
</script>

<Field data-invalid={effectiveInvalid} class={cn('min-w-0', className)}>
	<FieldLabel id={labelId}>{label}</FieldLabel>
	<div role="group" aria-labelledby={labelId} class="flex min-w-0 flex-wrap items-center gap-2">
		<DateInput
			{id}
			ariaLabel={startLabel}
			value={value.start}
			{locale}
			{minValue}
			{maxValue}
			{placeholder}
			{disabled}
			showCalendarTrigger={false}
			showHint={false}
			describedBy={edgeDescribedBy}
			ariaInvalid={effectiveInvalid}
			onValueChange={(iso) => commitEdge('start', iso)}
			class="min-w-40 flex-1"
		/>
		<DateInput
			ariaLabel={endLabel}
			value={value.end}
			{locale}
			{minValue}
			{maxValue}
			{placeholder}
			{disabled}
			showCalendarTrigger={false}
			showHint={false}
			describedBy={edgeDescribedBy}
			ariaInvalid={effectiveInvalid}
			onValueChange={(iso) => commitEdge('end', iso)}
			class="min-w-40 flex-1"
		/>
		<Popover.Root bind:open onOpenChange={handleOpenChange}>
			<Popover.Trigger>
				{#snippet child({ props })}
					<Button
						{...props}
						bind:ref={triggerRef}
						variant="outline"
						aria-label={calendarLabel}
						aria-haspopup="dialog"
						title={calendarLabel}
						{disabled}
						class="size-11 shrink-0 md:size-8"
					>
						<CalendarDaysIcon class="size-4" aria-hidden="true" />
					</Button>
				{/snippet}
			</Popover.Trigger>
			<Popover.Content
				class="w-[min(calc(100vw-2rem),46rem)] max-w-[calc(100vw-2rem)] p-0"
				align="start"
			>
				<div
					bind:this={panelEl}
					class="@container flex max-h-[calc(100dvh-2rem)] min-w-0 flex-col overflow-y-auto"
				>
					<div class="flex min-w-0 flex-col @md:flex-row">
						{#if presets !== undefined && presets.length > 0}
							<div
								role="group"
								aria-labelledby={presetsHeadingId}
								class="flex flex-col gap-2 border-b p-3 @md:w-44 @md:shrink-0 @md:border-e @md:border-b-0"
							>
								<p id={presetsHeadingId} class="text-xs font-medium text-muted-foreground">
									{presetsLabel}
								</p>
								<div class="flex flex-wrap gap-1 @md:flex-col @md:flex-nowrap @md:items-stretch">
									{#each presets as preset (preset.id)}
										<Button
											type="button"
											variant="ghost"
											size="sm"
											disabled={disabled || isPresetDisabled(preset)}
											aria-pressed={isPresetActive(preset)}
											onclick={() => handlePreset(preset)}
											class={cn(
												'h-11 justify-start md:h-8',
												isPresetActive(preset) &&
													'bg-secondary text-secondary-foreground hover:bg-secondary'
											)}
										>
											<span class="min-w-0 truncate" title={preset.label}>{preset.label}</span>
										</Button>
									{/each}
								</div>
							</div>
						{/if}
						<div class="min-w-0 flex-1">
							<RangeCalendar
								value={calendarValue}
								placeholder={calendarPlaceholder}
								minValue={minDate}
								maxValue={maxDate}
								numberOfMonths={numberOfMonths}
								{locale}
								{disabled}
								onValueChange={handleCalendarChange}
							/>
						</div>
					</div>
					<div class="flex flex-wrap items-center justify-between gap-2 border-t p-3">
						<Button
							type="button"
							variant="ghost"
							size="sm"
							disabled={disabled || draftIsEmpty}
							onclick={handleDraftClear}
						>
							<XIcon class="size-4 shrink-0" aria-hidden="true" />
							<span>{clearLabel}</span>
						</Button>
						<div class="ms-auto flex flex-wrap items-center justify-end gap-2">
							<Button
								type="button"
								variant="ghost"
								size="sm"
								{disabled}
								onclick={handleCancel}
							>
								{cancelLabel}
							</Button>
							<Button type="button" size="sm" {disabled} onclick={handleApply}>
								{applyLabel}
							</Button>
						</div>
					</div>
					<p id={statusId} role="status" aria-live="polite" class="sr-only">{announcement}</p>
				</div>
			</Popover.Content>
		</Popover.Root>
		{#if showClear}
			<Button
				type="button"
				variant="outline"
				aria-label={clearLabel}
				title={clearLabel}
				onclick={handleClear}
				class="size-11 shrink-0 md:size-8"
			>
				<XIcon class="size-4" aria-hidden="true" />
			</Button>
		{/if}
	</div>
	<FieldDescription id={hintId}>{hintText}</FieldDescription>
	{#if effectiveInvalid}
		<FieldError id={rangeErrorId}>{rangeErrorText}</FieldError>
	{/if}
</Field>
