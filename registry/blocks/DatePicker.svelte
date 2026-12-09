<script lang="ts">
	import { parseDate, type DateValue } from '@internationalized/date';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import { Calendar } from '#lib/components/ui/calendar/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import CalendarDaysIcon from '@lucide/svelte/icons/calendar-days';
	import XIcon from '@lucide/svelte/icons/x';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(''),
		placeholder = 'Pick a date',
		locale,
		minValue,
		maxValue,
		clearable = false,
		clearLabel = 'Clear date',
		disabled = false,
		id,
		ariaInvalid,
		defaultMonthIso,
		onValueChange,
		class: className
	}: {
		value?: string;
		placeholder?: string;
		locale?: string;
		minValue?: string;
		maxValue?: string;
		clearable?: boolean;
		clearLabel?: string;
		disabled?: boolean;
		id?: string;
		ariaInvalid?: boolean;
		defaultMonthIso?: string;
		onValueChange?: (iso: string) => void;
		class?: string;
	} = $props();

	let open = $state(false);
	let triggerRef = $state<HTMLElement | null>(null);

	function toDateValue(iso: string | undefined): DateValue | undefined {
		if (iso === undefined || iso === '') return undefined;
		try {
			return parseDate(iso);
		} catch {
			return undefined;
		}
	}

	const uid = $props.id();

	const selected = $derived(toDateValue(value));
	const minDate = $derived(toDateValue(minValue));
	const maxDate = $derived(toDateValue(maxValue));

	const isInvalid = $derived.by(() => {
		if (value === '') {
			return false;
		}
		if (selected == null) {
			return true;
		}
		const iso = selected.toString();
		if (minDate !== undefined && iso < minDate.toString()) {
			return true;
		}
		if (maxDate !== undefined && iso > maxDate.toString()) {
			return true;
		}
		return false;
	});
	const effectiveAriaInvalid = $derived(ariaInvalid === true || isInvalid);

	const calendarPlaceholder = $derived(
		selected ?? (defaultMonthIso !== undefined ? toDateValue(defaultMonthIso) : undefined)
	);

	const formatted = $derived(
		selected == null
			? ''
			: new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'UTC' }).format(
					selected.toDate('UTC')
				)
	);

	const showClear = $derived(clearable && !disabled && value !== '');

	function handleSelect(next: DateValue | undefined): void {
		if (next == null) return;
		const iso = next.toString();
		value = iso;
		onValueChange?.(iso);
		open = false;
		triggerRef?.focus();
	}

	function handleClear(): void {
		value = '';
		onValueChange?.('');
		triggerRef?.focus();
	}
</script>

<div class="@container flex h-9 w-full min-w-0 items-center rounded-md border border-input bg-background">
	<Popover.Root bind:open>
		<Popover.Trigger>
			{#snippet child({ props })}
				<Button
					{...props}
					bind:ref={triggerRef}
					variant="ghost"
					id={id ?? uid}
					aria-invalid={effectiveAriaInvalid ? true : undefined}
					title={formatted === '' ? undefined : formatted}
					{disabled}
					class={cn(
						'h-9 min-w-0 flex-1 shrink justify-start text-left font-normal',
						showClear && 'rounded-r-none',
						selected == null && 'text-muted-foreground',
						className
					)}
				>
					<CalendarDaysIcon class="size-4 shrink-0 opacity-50" aria-hidden="true" />
					<span class="min-w-0 flex-1 truncate">{formatted === '' ? placeholder : formatted}</span>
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
	{#if showClear}
		<Button
			variant="ghost"
			size="icon-lg"
			aria-label={clearLabel}
			title={clearLabel}
			onclick={handleClear}
			class="h-9 shrink-0 rounded-l-none"
		>
			<XIcon class="size-4" aria-hidden="true" />
		</Button>
	{/if}
</div>
