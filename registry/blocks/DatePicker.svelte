<script lang="ts">
	import { parseDate, type DateValue } from '@internationalized/date';
	import * as Popover from '#lib/components/ui/popover/index.js';
	import { Calendar } from '#lib/components/ui/calendar/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import CalendarDaysIcon from '@lucide/svelte/icons/calendar-days';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(''),
		placeholder = 'Pick a date',
		locale = 'en-US',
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
		disabled?: boolean;
		id?: string;
		ariaInvalid?: boolean;
		defaultMonthIso?: string;
		onValueChange?: (iso: string) => void;
		class?: string;
	} = $props();

	let open = $state(false);
	let triggerRef = $state<HTMLElement | null>(null);

	function toDateValue(iso: string): DateValue | undefined {
		if (iso === '') return undefined;
		try {
			return parseDate(iso);
		} catch {
			return undefined;
		}
	}

	const selected = $derived(toDateValue(value));

	const calendarPlaceholder = $derived(
		selected ?? (defaultMonthIso !== undefined ? toDateValue(defaultMonthIso) : undefined)
	);

	const formatted = $derived(
		selected == null
			? ''
			: new Intl.DateTimeFormat(locale, { dateStyle: 'medium' }).format(selected.toDate('UTC'))
	);

	function handleSelect(next: DateValue | undefined): void {
		if (next == null) return;
		const iso = next.toString();
		value = iso;
		onValueChange?.(iso);
		open = false;
		triggerRef?.focus();
	}
</script>

<Popover.Root bind:open>
	<Popover.Trigger>
		{#snippet child({ props })}
			<Button
				{...props}
				bind:ref={triggerRef}
				variant="outline"
				{id}
				aria-invalid={ariaInvalid}
				{disabled}
				class={cn(
					'w-full min-w-0 justify-start text-left font-normal',
					selected == null && 'text-muted-foreground',
					className
				)}
			>
				<CalendarDaysIcon class="size-4 shrink-0 opacity-50" aria-hidden="true" />
				<span class="truncate">{formatted === '' ? placeholder : formatted}</span>
			</Button>
		{/snippet}
	</Popover.Trigger>
	<Popover.Content class="w-auto p-0" align="start">
		<Calendar type="single" value={selected} placeholder={calendarPlaceholder} {locale} {disabled} onValueChange={handleSelect} />
	</Popover.Content>
</Popover.Root>
