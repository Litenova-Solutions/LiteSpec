<script lang="ts" module>
	import type { TimeInputLabels } from './TimeInput.svelte';

	// A zone the consumer lists: its IANA name and the name the select shows before the offset.
	export interface DateTimeZoneOption {
		id: string;
		label: string;
	}

	// Every visible word the item draws. The consumer supplies them localized.
	export interface DateTimeInputLabels {
		date: string;
		time: string;
		zone: string;
		calendar: string;
		clear: string;
		dateInvalid: string;
		// Shown when only one of the date and the time is filled.
		incomplete: string;
		resolved: string;
		gap: string;
		overlap: string;
		earlier: string;
		later: string;
		timeWords: TimeInputLabels;
	}
</script>

<script lang="ts">
	import { untrack } from 'svelte';
	import DateInput from './DateInput.svelte';
	import TimeInput from './TimeInput.svelte';
	import { instantOf, localOf, zoneOffsetText, type LocalDateTime, type MinuteStep } from './date-time-helpers.js';
	import { formatMoment, type MomentPattern } from './value-format.js';
	import * as NativeSelect from '#lib/components/ui/native-select/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Field, FieldError, FieldLabel, FieldLegend, FieldSet } from '#lib/components/ui/field/index.js';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(null),
		zone = $bindable(),
		zones,
		label,
		labels,
		entryFormats,
		error,
		locale = 'en-GB',
		hour12 = false,
		minuteStep,
		invalid = $bindable(false),
		disabled = false,
		id,
		name,
		class: className
	}: {
		// The instant as ISO 8601 text with its offset, or null for no moment. It changes only when the wall time resolves.
		value?: string | null;
		// The IANA zone the wall time is read in, such as Europe/Amsterdam. Changing it re-reads the shown time in that zone.
		zone: string;
		zones: readonly DateTimeZoneOption[];
		label: string;
		labels: DateTimeInputLabels;
		// The moment pattern of the entry point, which shows the resolved instant.
		entryFormats: { moment: MomentPattern };
		// A caller's error text. It replaces the gap and overlap messages and marks the field invalid.
		error?: string | undefined;
		// Locale of the date field and the month names. Defaults to en-GB.
		locale?: string | undefined;
		hour12?: boolean | undefined;
		minuteStep?: MinuteStep | undefined;
		// True while the field shows a wall time that does not resolve: an incomplete or invalid part, a gap, or an overlap not yet chosen.
		invalid?: boolean | undefined;
		disabled?: boolean | undefined;
		id?: string | undefined;
		// Form field name. A hidden field carries the instant.
		name?: string | undefined;
		class?: string | undefined;
	} = $props();

	const generatedId = $props.id();
	const baseId = $derived(id ?? generatedId);
	const dateId = $derived(`${baseId}-date`);
	const timeId = $derived(`${baseId}-time`);
	const zoneId = $derived(`${baseId}-zone`);
	const errorId = $derived(`${baseId}-error`);
	const resolvedId = $derived(`${baseId}-resolved`);

	// The date and time the user typed and has not yet resolved. Null while the field shows the bound value.
	let draftDate = $state<string | null>(null);
	let draftTime = $state<string | null>(null);
	let dateInvalid = $state(false);
	let timeInvalid = $state(false);
	let problem = $state<'gap' | 'overlap' | 'incomplete' | null>(null);
	let pending = $state<{ earlier: string; later: string } | null>(null);
	// The value the item last bound. A value set from outside clears the drafts.
	let bound: string | null = untrack(() => value ?? null);

	const fromValue = $derived<LocalDateTime>(value === null || value === undefined || zone === '' ? { date: '', time: '' } : localOf(value, zone));
	const shownDate = $derived(draftDate ?? fromValue.date);
	const shownTime = $derived(draftTime ?? fromValue.time);
	const reference = $derived<string | null>(
		value !== null && value !== undefined ? value : shownDate !== '' ? `${shownDate}T12:00:00Z` : null
	);
	const zoneOptions = $derived(
		zones.map((option) => ({
			id: option.id,
			text: reference === null ? option.label : `${option.label} (${zoneOffsetText(reference, option.id)})`
		}))
	);
	const resolvedText = $derived(
		value === null || value === undefined ? '' : formatMoment(value, entryFormats.moment, locale)
	);
	const errorText = $derived(
		error !== undefined && error !== ''
			? error
			: problem === 'gap'
				? labels.gap
				: problem === 'overlap'
					? labels.overlap
					: problem === 'incomplete'
						? labels.incomplete
						: undefined
	);
	const childDescribedBy = $derived(errorText !== undefined ? errorId : undefined);

	$effect(() => {
		const current = value ?? null;
		untrack(() => {
			if (current === bound) return;
			bound = current;
			draftDate = null;
			draftTime = null;
			problem = null;
			pending = null;
		});
	});

	function bindValue(next: string | null): void {
		bound = next;
		if (next !== (value ?? null)) value = next;
	}

	// Resolves the shown date and time. A gap or an unchosen overlap leaves the bound value as it was.
	function resolve(): void {
		problem = null;
		pending = null;
		if (dateInvalid || timeInvalid || shownDate === '' || shownTime === '') {
			if (shownDate === '' && shownTime === '' && !dateInvalid && !timeInvalid) {
				draftDate = null;
				draftTime = null;
			}
			const half = !dateInvalid && !timeInvalid && (shownDate === '') !== (shownTime === '');
			if (half) problem = 'incomplete';
			invalid = dateInvalid || timeInvalid || half;
			bindValue(null);
			return;
		}
		const result = instantOf({ date: shownDate, time: shownTime }, zone);
		if (result.kind === 'ok') {
			draftDate = null;
			draftTime = null;
			invalid = false;
			bindValue(result.instant);
			return;
		}
		invalid = true;
		if (result.kind === 'gap') {
			problem = 'gap';
		} else {
			problem = 'overlap';
			pending = { earlier: result.earlier, later: result.later };
		}
	}

	function choose(instant: string): void {
		draftDate = null;
		draftTime = null;
		problem = null;
		pending = null;
		invalid = false;
		bindValue(instant);
	}

	function changeZone(next: string): void {
		zone = next;
		if (draftDate !== null || draftTime !== null) resolve();
	}
</script>

<FieldSet data-invalid={invalid || errorText !== undefined} class={cn('@container min-w-0', className)}>
	<FieldLegend variant="label">{label}</FieldLegend>
	<div class="grid grid-cols-1 gap-3 @md:grid-cols-2">
		<DateInput
			id={dateId}
			label={labels.date}
			bind:value={() => shownDate, (next) => (draftDate = next)}
			{locale}
			clearable
			calendarLabel={labels.calendar}
			clearLabel={labels.clear}
			invalidLabel={labels.dateInvalid}
			showHint={false}
			{disabled}
			describedBy={childDescribedBy}
			onInvalidChange={(bad) => {
				dateInvalid = bad;
				resolve();
			}}
		/>
		<TimeInput
			id={timeId}
			label={labels.time}
			bind:value={() => shownTime, (next) => (draftTime = next)}
			{hour12}
			{minuteStep}
			labels={labels.timeWords}
			{disabled}
			describedBy={childDescribedBy}
			onInvalidChange={(bad) => {
				timeInvalid = bad;
				resolve();
			}}
		/>
	</div>
	<Field>
		<FieldLabel for={zoneId}>{labels.zone}</FieldLabel>
		<NativeSelect.Root
			id={zoneId}
			class="w-full"
			value={zone}
			{disabled}
			aria-describedby={childDescribedBy}
			onchange={(event) => changeZone(event.currentTarget.value)}
		>
			{#each zoneOptions as option (option.id)}
				<NativeSelect.Option value={option.id}>{option.text}</NativeSelect.Option>
			{/each}
		</NativeSelect.Root>
	</Field>
	{#if errorText !== undefined}
		<FieldError id={errorId}>{errorText}</FieldError>
	{/if}
	{#if pending !== null}
		{@const choice = pending}
		<div role="group" aria-label={labels.overlap} aria-describedby={errorId} class="flex flex-wrap gap-2">
			<Button variant="outline" size="sm" {disabled} class="min-h-11 @md:min-h-8" onclick={() => choose(choice.earlier)}>
				{labels.earlier} ({zoneOffsetText(choice.earlier, zone)})
			</Button>
			<Button variant="outline" size="sm" {disabled} class="min-h-11 @md:min-h-8" onclick={() => choose(choice.later)}>
				{labels.later} ({zoneOffsetText(choice.later, zone)})
			</Button>
		</div>
	{/if}
	<p id={resolvedId} class="text-sm text-muted-foreground" aria-live="polite">
		{#if resolvedText !== ''}
			{labels.resolved} <span class="font-medium text-foreground">{resolvedText}</span>
		{/if}
	</p>
	{#if name !== undefined}
		<input type="hidden" {name} value={value ?? ''} />
	{/if}
</FieldSet>
