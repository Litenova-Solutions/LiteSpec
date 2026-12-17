<script lang="ts" module>
	import type { ComparisonKind, Period, PeriodPreset } from './period-helpers.js';

	export type { ComparisonKind, Period, PeriodPreset };

	/** A preset the picker offers: one of the calendar presets, or a custom range typed or picked by the user. */
	export type PeriodPickerPreset = PeriodPreset | 'custom';

	/** The period the picker holds. A comparison of null draws no comparison period. */
	export interface PeriodPickerValue {
		period: Period;
		preset: PeriodPickerPreset;
		comparison: ComparisonKind | null;
	}

	/** Every visible word the picker draws, and the two text functions the consumer supplies. */
	export interface PeriodPickerLabels {
		legend: string;
		presets: Record<PeriodPickerPreset, string>;
		previous: string;
		next: string;
		/** The drawn period, for example a month name and year. Announced when it changes. */
		periodText: (period: Period, preset: PeriodPickerPreset) => string;
		comparison: string;
		comparisons: Record<ComparisonKind | 'none', string>;
		/** The comparison period, drawn under the period. */
		comparisonText: (period: Period, kind: ComparisonKind) => string;
		/** The words of the custom range fields and their calendar. */
		custom: {
			label: string;
			startLabel: string;
			endLabel: string;
			calendarLabel: string;
			clearLabel: string;
			rangeErrorLabel: string;
			invalidLabel: string;
			applyLabel: string;
			cancelLabel: string;
		};
	}
</script>

<script lang="ts">
	import * as ToggleGroup from '#lib/components/ui/toggle-group/index.js';
	import * as NativeSelect from '#lib/components/ui/native-select/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Field, FieldLabel, FieldLegend, FieldSet } from '#lib/components/ui/field/index.js';
	import ChevronLeftIcon from '@lucide/svelte/icons/chevron-left';
	import ChevronRightIcon from '@lucide/svelte/icons/chevron-right';
	import { cn } from '#lib/utils.js';
	import DateRangePicker, { type DateRangeValue } from './DateRangePicker.svelte';
	import {
		comparisonOf,
		isCalendarDay,
		periodOf,
		shiftPeriod
	} from './period-helpers.js';

	let {
		value = $bindable(),
		anchor,
		fiscalYearStartMonth = 1,
		presets = ['month', 'quarter', 'fiscal-year', 'year', 'custom'],
		comparisons = ['previous-period', 'same-period-last-year'],
		labels,
		locale,
		disabled = false,
		onChange,
		class: className
	}: {
		value: PeriodPickerValue;
		// Today as YYYY-MM-DD. The calendar presets name the period that holds this day.
		anchor: string;
		fiscalYearStartMonth?: number;
		// Which presets the toggle group offers, in order.
		presets?: readonly PeriodPickerPreset[];
		// Which comparisons the select offers. An empty list draws no select.
		comparisons?: readonly ComparisonKind[];
		labels: PeriodPickerLabels;
		locale?: string | undefined;
		disabled?: boolean;
		onChange?: (next: PeriodPickerValue) => void;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const comparisonId = `${uid}-comparison`;
	const customId = `${uid}-custom`;

	const periodText = $derived(labels.periodText(value.period, value.preset));
	const comparisonText = $derived(
		value.comparison === null ? '' : labels.comparisonText(comparisonOf(value.period, value.comparison), value.comparison)
	);
	const customRange = $derived<DateRangeValue>({ start: value.period.from, end: value.period.to });
	const stepDisabled = $derived(disabled || value.preset === 'custom');

	function commit(next: PeriodPickerValue): void {
		value = next;
		onChange?.(next);
	}

	function handlePreset(next: string): void {
		// The toggle group reports an empty value when the pressed preset is pressed again; the held preset stays.
		if (next === '' || next === value.preset) return;
		const preset = next as PeriodPickerPreset;
		const period =
			preset === 'custom' ? value.period : periodOf(preset, anchor, { fiscalYearStartMonth });
		commit({ period, preset, comparison: value.comparison });
	}

	function step(steps: number): void {
		if (value.preset === 'custom') return;
		const period = shiftPeriod(value.period, value.preset, steps);
		commit({ period, preset: value.preset, comparison: value.comparison });
	}

	function handleCustom(range: DateRangeValue): void {
		// An empty, unreal or reversed edge keeps the last valid period; the range field draws its own message.
		if (!isCalendarDay(range.start) || !isCalendarDay(range.end) || range.start > range.end) return;
		const period = { from: range.start, to: range.end };
		if (period.from === value.period.from && period.to === value.period.to) return;
		commit({ period, preset: 'custom', comparison: value.comparison });
	}

	function handleComparison(event: Event & { currentTarget: HTMLSelectElement }): void {
		const kind = event.currentTarget.value;
		const comparison = kind === 'none' ? null : (kind as ComparisonKind);
		if (comparison === value.comparison) return;
		commit({ period: value.period, preset: value.preset, comparison });
	}
</script>

<FieldSet class={cn('@container grid min-w-0 gap-3', className)} {disabled}>
	<FieldLegend variant="label">{labels.legend}</FieldLegend>

	<ToggleGroup.Root
		type="single"
		variant="outline"
		size="sm"
		value={value.preset}
		onValueChange={handlePreset}
		{disabled}
		class="flex-wrap"
	>
		{#each presets as preset (preset)}
			<ToggleGroup.Item value={preset} class="min-h-11 md:min-h-8">{labels.presets[preset]}</ToggleGroup.Item>
		{/each}
	</ToggleGroup.Root>

	<div class="flex min-w-0 items-center gap-2">
		<Button
			type="button"
			variant="outline"
			aria-label={labels.previous}
			title={labels.previous}
			disabled={stepDisabled}
			onclick={() => step(-1)}
			class="size-11 shrink-0 md:size-8"
		>
			<ChevronLeftIcon class="size-4 rtl:rotate-180" aria-hidden="true" />
		</Button>
		<p aria-live="polite" class="min-w-0 flex-1 text-center font-medium break-words">{periodText}</p>
		<Button
			type="button"
			variant="outline"
			aria-label={labels.next}
			title={labels.next}
			disabled={stepDisabled}
			onclick={() => step(1)}
			class="size-11 shrink-0 md:size-8"
		>
			<ChevronRightIcon class="size-4 rtl:rotate-180" aria-hidden="true" />
		</Button>
	</div>

	{#if comparisonText !== ''}
		<p class="text-center text-sm text-muted-foreground break-words">{comparisonText}</p>
	{/if}

	{#if comparisons.length > 0}
		<Field class="min-w-0">
			<FieldLabel for={comparisonId}>{labels.comparison}</FieldLabel>
			<NativeSelect.Root
				id={comparisonId}
				class="w-full"
				{disabled}
				value={value.comparison ?? 'none'}
				onchange={handleComparison}
			>
				<NativeSelect.Option value="none">{labels.comparisons.none}</NativeSelect.Option>
				{#each comparisons as kind (kind)}
					<NativeSelect.Option value={kind}>{labels.comparisons[kind]}</NativeSelect.Option>
				{/each}
			</NativeSelect.Root>
		</Field>
	{/if}

	{#if value.preset === 'custom'}
		<DateRangePicker
			id={customId}
			value={customRange}
			label={labels.custom.label}
			startLabel={labels.custom.startLabel}
			endLabel={labels.custom.endLabel}
			calendarLabel={labels.custom.calendarLabel}
			clearLabel={labels.custom.clearLabel}
			rangeErrorLabel={labels.custom.rangeErrorLabel}
			invalidLabel={labels.custom.invalidLabel}
			applyLabel={labels.custom.applyLabel}
			cancelLabel={labels.custom.cancelLabel}
			{locale}
			{disabled}
			onValueChange={handleCustom}
		/>
	{/if}
</FieldSet>
