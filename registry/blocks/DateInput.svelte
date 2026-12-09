<script lang="ts">
	import { CalendarDate, parseDate, toCalendarDate, type DateValue } from '@internationalized/date';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import { Calendar } from '#lib/components/ui/calendar/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import CalendarDaysIcon from '@lucide/svelte/icons/calendar-days';
	import XIcon from '@lucide/svelte/icons/x';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(''),
		locale,
		minValue,
		maxValue,
		placeholder,
		showCalendarTrigger = true,
		calendarLabel = 'Open calendar',
		clearable = false,
		clearLabel = 'Clear date',
		disabled = false,
		readonly = false,
		id,
		name,
		ariaInvalid = false,
		onValueChange,
		onInvalidChange,
		class: className
	}: {
		value?: string;
		locale?: string;
		minValue?: string;
		maxValue?: string;
		placeholder?: string;
		showCalendarTrigger?: boolean;
		calendarLabel?: string;
		clearable?: boolean;
		clearLabel?: string;
		disabled?: boolean;
		readonly?: boolean;
		id?: string;
		name?: string;
		ariaInvalid?: boolean;
		onValueChange?: (iso: string) => void;
		onInvalidChange?: (invalid: boolean) => void;
		class?: string;
	} = $props();

	const generatedId = $props.id();
	const inputId = $derived(id ?? generatedId);

	let open = $state(false);
	let inputRef = $state<HTMLInputElement | null>(null);
	let editing = $state(false);
	let draft = $state('');
	let invalid = $state(false);

	function strictCalendarDate(year: number, month: number, day: number): CalendarDate | undefined {
		if (!Number.isInteger(year) || !Number.isInteger(month) || !Number.isInteger(day)) {
			return undefined;
		}
		if (month < 1 || month > 12 || day < 1 || day > 31) {
			return undefined;
		}
		const candidate = new CalendarDate(year, month, day);
		// CalendarDate clamps an impossible day (31 February becomes 28 February)
		// instead of throwing, so only an exact round trip is a real calendar date.
		if (candidate.year !== year || candidate.month !== month || candidate.day !== day) {
			return undefined;
		}
		return candidate;
	}

	function parseIsoDate(iso: string | undefined): CalendarDate | undefined {
		if (iso === undefined || iso === '') return undefined;
		try {
			return parseDate(iso);
		} catch {
			return undefined;
		}
	}

	function localeIsDayFirst(activeLocale: string | undefined): boolean {
		try {
			const probe = new CalendarDate(2000, 1, 2).toDate('UTC');
			const parts = new Intl.DateTimeFormat(activeLocale, {
				day: 'numeric',
				month: 'numeric',
				year: 'numeric',
				timeZone: 'UTC'
			}).formatToParts(probe);
			const dayIndex = parts.findIndex((part) => part.type === 'day');
			const monthIndex = parts.findIndex((part) => part.type === 'month');
			if (dayIndex === -1 || monthIndex === -1) return true;
			return dayIndex < monthIndex;
		} catch {
			return true;
		}
	}

	const dayFirst = $derived(localeIsDayFirst(locale));

	function parseTypedDate(raw: string, preferDayFirst: boolean): CalendarDate | undefined {
		const trimmed = raw.trim();
		if (trimmed === '') return undefined;
		const isoParts = /^(\d{4})-(\d{1,2})-(\d{1,2})$/.exec(trimmed);
		if (isoParts) {
			const padded = `${isoParts[1]}-${isoParts[2].padStart(2, '0')}-${isoParts[3].padStart(2, '0')}`;
			try {
				return parseDate(padded);
			} catch {
				return undefined;
			}
		}
		const parts = /^(\d{1,2})[./-](\d{1,2})[./-](\d{4})$/.exec(trimmed);
		if (!parts) return undefined;
		const first = Number(parts[1]);
		const second = Number(parts[2]);
		const year = Number(parts[3]);
		const orders: readonly boolean[] = preferDayFirst ? [true, false] : [false, true];
		for (const isDayFirst of orders) {
			const candidate = strictCalendarDate(
				year,
				isDayFirst ? second : first,
				isDayFirst ? first : second
			);
			if (candidate !== undefined) return candidate;
		}
		return undefined;
	}

	function formatDisplay(date: CalendarDate, preferDayFirst: boolean): string {
		const iso = date.toString();
		try {
			const formatted = new Intl.DateTimeFormat(locale, {
				day: '2-digit',
				month: '2-digit',
				year: 'numeric',
				timeZone: 'UTC'
			}).format(date.toDate('UTC'));
			const reparsed = parseTypedDate(formatted, preferDayFirst);
			return reparsed !== undefined && reparsed.toString() === iso ? formatted : iso;
		} catch {
			return iso;
		}
	}

	const selected = $derived(parseTypedDate(value, dayFirst));
	const minDate = $derived(parseIsoDate(minValue));
	const maxDate = $derived(parseIsoDate(maxValue));
	const draftDate = $derived(parseTypedDate(draft, dayFirst));
	const calendarPlaceholder = $derived(draftDate ?? selected);
	const displayFromValue = $derived(
		selected === undefined ? '' : formatDisplay(selected, dayFirst)
	);
	const shownText = $derived(editing || invalid ? draft : displayFromValue);
	const effectiveInvalid = $derived(ariaInvalid || invalid);
	const showClear = $derived(
		clearable && !disabled && !readonly && (value !== '' || shownText !== '')
	);

	function isWithinBounds(date: CalendarDate): boolean {
		if (minDate !== undefined && date.compare(minDate) < 0) return false;
		if (maxDate !== undefined && date.compare(maxDate) > 0) return false;
		return true;
	}

	function applyIso(iso: string): void {
		if (iso !== value) {
			value = iso;
			onValueChange?.(iso);
		}
		invalid = false;
		onInvalidChange?.(false);
	}

	function applyDate(date: CalendarDate): void {
		draft = formatDisplay(date, dayFirst);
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
		if (parsed !== undefined && isWithinBounds(parsed)) {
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
		if (next == null) return;
		applyDate(toCalendarDate(next));
		open = false;
		inputRef?.focus();
	}

	function stepDay(days: number): boolean {
		const base = draftDate ?? selected;
		if (base === undefined) return false;
		const stepped = base.add({ days });
		if (!isWithinBounds(stepped)) return false;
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

<div class={cn('@container w-full min-w-0', className)}>
	<div
		class={cn(
			'flex h-9 w-full min-w-0 items-center rounded-md border border-input bg-background pr-1 transition-colors focus-within:border-ring focus-within:ring-2 focus-within:ring-ring',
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
			autocomplete="off"
			spellcheck={false}
			class="h-full min-w-0 flex-1 rounded-none border-0 bg-transparent px-2.5 focus-visible:border-0 focus-visible:ring-0 aria-invalid:border-transparent aria-invalid:ring-0 dark:bg-transparent"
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
				class="shrink-0 text-muted-foreground hover:text-foreground"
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
							class="shrink-0 text-muted-foreground hover:text-foreground"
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
	{#if name !== undefined}
		<input type="hidden" {name} value={value} />
	{/if}
</div>
