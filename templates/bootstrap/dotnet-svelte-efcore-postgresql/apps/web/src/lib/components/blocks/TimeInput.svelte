<script lang="ts" module>
	// Messages the item draws: the invalid-time text, the two step buttons and the am and pm words of a 12-hour time.
	export interface TimeInputLabels {
		invalid: string;
		increase: string;
		decrease: string;
		am: string;
		pm: string;
	}
</script>

<script lang="ts">
	import { formatTimeText, isTimeOfDay, parseTimeText, stepTime, type MinuteStep } from './date-time-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Field, FieldDescription, FieldError, FieldLabel } from '#lib/components/ui/field/index.js';
	import ChevronDownIcon from '@lucide/svelte/icons/chevron-down';
	import ChevronUpIcon from '@lucide/svelte/icons/chevron-up';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(''),
		label,
		description,
		error,
		describedBy,
		hour12 = false,
		minuteStep,
		disabled = false,
		id,
		name,
		labels,
		onInvalidChange,
		class: className
	}: {
		// The time as HH:mm, or '' for no time. It changes only when the typed text parses or a step button is pressed.
		value?: string;
		label: string;
		description?: string | undefined;
		// A caller's error text. It replaces the invalid text and marks the field invalid.
		error?: string | undefined;
		// Id of the element that describes the field, added to the field's own description and error.
		describedBy?: string | undefined;
		// Shows and reads a 12-hour time with the am and pm words from labels. Defaults to a 24-hour time.
		hour12?: boolean | undefined;
		// Draws the step buttons, which move the time by this many minutes: a whole number from 1 to 60 that divides 60.
		minuteStep?: MinuteStep | undefined;
		disabled?: boolean | undefined;
		id?: string | undefined;
		// Form field name. A hidden field carries the time as HH:mm.
		name?: string | undefined;
		labels: TimeInputLabels;
		// Called after each commit of typed text or a step with whether the text is invalid. A refused text leaves value as it was.
		onInvalidChange?: ((invalid: boolean) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const generatedId = $props.id();
	const inputId = $derived(id ?? generatedId);
	const descriptionId = $derived(`${inputId}-description`);
	const errorId = $derived(`${inputId}-error`);
	const markers = $derived({ am: labels.am, pm: labels.pm });

	// The text the user typed and has not yet committed. Null while the field shows the bound value.
	let draft = $state<string | null>(null);
	let problem = $state(false);

	const shownValue = $derived(value === '' ? '' : isTimeOfDay(value) ? formatTimeText(value, hour12, markers) : value);
	const shownText = $derived(draft ?? shownValue);
	const errorText = $derived(error !== undefined && error !== '' ? error : problem ? labels.invalid : undefined);
	const invalid = $derived(errorText !== undefined);
	const describedByIds = $derived(
		[describedBy, description !== undefined && description !== '' ? descriptionId : undefined, errorText !== undefined ? errorId : undefined]
			.filter((part) => part !== undefined && part !== '')
			.join(' ')
	);

	function apply(next: string): void {
		draft = null;
		problem = false;
		value = next;
		onInvalidChange?.(false);
	}

	// Commits the typed text. A text that does not parse keeps the bound value and marks the field.
	function commit(): boolean {
		if (draft === null) return true;
		const parsed = parseTimeText(draft, hour12, markers);
		if (!parsed.ok && parsed.code === 'invalid') {
			problem = true;
			onInvalidChange?.(true);
			return false;
		}
		apply(parsed.ok ? parsed.time : '');
		return true;
	}

	function nudge(direction: 'up' | 'down'): void {
		if (minuteStep === undefined) return;
		apply(stepTime(value, direction, minuteStep));
	}

	function handleKeydown(event: KeyboardEvent): void {
		if (event.key !== 'Enter') return;
		// Inside a form, a valid time is committed and the form may submit; an invalid one stays on the field.
		if (!commit()) event.preventDefault();
	}
</script>

<Field data-invalid={invalid} class={cn('min-w-0', className)}>
	<FieldLabel for={inputId}>{label}</FieldLabel>
	{#if description !== undefined && description !== ''}
		<FieldDescription id={descriptionId}>{description}</FieldDescription>
	{/if}
	<div class="flex min-w-0 items-center gap-1">
		<Input
			id={inputId}
			type="text"
			inputmode="numeric"
			autocomplete="off"
			spellcheck={false}
			value={shownText}
			{disabled}
			aria-invalid={invalid}
			aria-describedby={describedByIds === '' ? undefined : describedByIds}
			class={cn('h-11 min-w-0 flex-1 text-base md:h-9 md:text-sm', invalid && 'border-destructive')}
			onblur={() => commit()}
			onkeydown={handleKeydown}
			oninput={(event) => {
				draft = event.currentTarget.value;
				problem = false;
			}}
		/>
		{#if minuteStep !== undefined}
			<Button
				variant="outline"
				size="icon"
				aria-label={labels.decrease}
				title={labels.decrease}
				{disabled}
				onclick={() => nudge('down')}
				class="size-11 shrink-0 md:size-9"
			>
				<ChevronDownIcon class="size-4" aria-hidden="true" />
			</Button>
			<Button
				variant="outline"
				size="icon"
				aria-label={labels.increase}
				title={labels.increase}
				{disabled}
				onclick={() => nudge('up')}
				class="size-11 shrink-0 md:size-9"
			>
				<ChevronUpIcon class="size-4" aria-hidden="true" />
			</Button>
		{/if}
	</div>
	{#if errorText !== undefined}
		<FieldError id={errorId}>{errorText}</FieldError>
	{/if}
	{#if name !== undefined}
		<input type="hidden" {name} value={value} />
	{/if}
</Field>
