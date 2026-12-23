<script lang="ts" module>
	import type { MoneyParseErrorCode } from './money-input-helpers.js';

	// Messages the item draws for a typed amount that does not parse, by the parse code.
	export type MoneyInputLabels = Record<MoneyParseErrorCode, string>;
</script>

<script lang="ts">
	import { formatMoneyInputText, parseMoneyText } from './money-input-helpers.js';
	import type { DecimalText } from './table-helpers.js';
	import { Field, FieldDescription, FieldError, FieldLabel } from '#lib/components/ui/field/index.js';
	import * as InputGroup from '#lib/components/ui/input-group/index.js';
	import { cn } from '#lib/utils.js';

	let {
		value = $bindable(null),
		currency,
		label,
		description,
		error,
		required = false,
		disabled = false,
		allowNegative = false,
		locale = 'en-GB',
		id,
		name,
		labels,
		onChange,
		class: className
	}: {
		// The exact amount as decimal text, or null for no amount. It changes only when the typed text parses.
		value?: DecimalText | null;
		// The ISO 4217 code of the amount. It sets the decimals accepted and the code shown at the end of the field.
		currency: string;
		label: string;
		description?: string | undefined;
		// A caller's error text. It replaces the parse message and marks the field invalid.
		error?: string | undefined;
		required?: boolean | undefined;
		disabled?: boolean | undefined;
		allowNegative?: boolean | undefined;
		// Locale of the separators typed and shown. Defaults to en-GB.
		locale?: string | undefined;
		id?: string | undefined;
		// Form field name. A hidden field carries the parsed amount.
		name?: string | undefined;
		labels: MoneyInputLabels;
		// Called with the amount after a typed amount parses, or null when the field is cleared.
		onChange?: ((amount: DecimalText | null) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const generatedId = $props.id();
	const inputId = $derived(id ?? generatedId);
	const descriptionId = $derived(`${inputId}-description`);
	const errorId = $derived(`${inputId}-error`);

	// The text the user typed and has not yet committed. Null while the field shows the bound value.
	let draft = $state<string | null>(null);
	let problem = $state<MoneyParseErrorCode | null>(null);

	const shownValue = $derived(value === null ? '' : formatMoneyInputText(value, currency, { locale }));
	const shownText = $derived(draft ?? shownValue);
	const errorText = $derived(error !== undefined && error !== '' ? error : problem === null ? undefined : labels[problem]);
	const invalid = $derived(errorText !== undefined);
	const describedByIds = $derived(
		[description !== undefined && description !== '' ? descriptionId : undefined, errorText !== undefined ? errorId : undefined]
			.filter((part) => part !== undefined)
			.join(' ')
	);

	// Commits the typed text. Returns false when it does not parse, and then the bound value stays as it was.
	function commit(): boolean {
		if (draft === null) return true;
		const typed = draft;
		if (typed.trim() === '') {
			if (required) {
				problem = 'empty';
				return false;
			}
			apply(null);
			return true;
		}
		const result = parseMoneyText(typed, currency, { locale, allowNegative });
		if (!result.ok) {
			problem = result.code;
			return false;
		}
		apply(result.amount);
		return true;
	}

	function apply(next: DecimalText | null): void {
		problem = null;
		draft = null;
		if (next !== value) {
			value = next;
			onChange?.(next);
		}
	}

	function handleKeydown(event: KeyboardEvent): void {
		if (event.key !== 'Enter') return;
		// Inside a form, a valid amount is committed and the form may submit; an invalid one stays on the field.
		if (!commit()) event.preventDefault();
	}
</script>

<Field data-invalid={invalid} class={cn('min-w-0', className)}>
	<FieldLabel for={inputId}>{label}</FieldLabel>
	<InputGroup.Root class={cn('h-11 md:h-9 has-disabled:bg-transparent has-disabled:opacity-100 dark:has-disabled:bg-transparent', invalid && 'border-destructive')}>
		<InputGroup.Input
			id={inputId}
			type="text"
			inputmode="decimal"
			autocomplete="off"
			spellcheck={false}
			value={shownText}
			{disabled}
			aria-required={required}
			aria-invalid={invalid}
			aria-describedby={describedByIds === '' ? undefined : describedByIds}
			class="min-w-0 text-base md:text-sm"
			onblur={() => commit()}
			onkeydown={handleKeydown}
			oninput={(event) => {
				draft = event.currentTarget.value;
				problem = null;
			}}
		/>
		<InputGroup.Addon align="inline-end" class="text-foreground group-data-[disabled=true]/input-group:opacity-100">
			<InputGroup.Text>{currency}</InputGroup.Text>
		</InputGroup.Addon>
	</InputGroup.Root>
	{#if description !== undefined && description !== ''}
		<FieldDescription id={descriptionId}>{description}</FieldDescription>
	{/if}
	{#if errorText !== undefined}
		<FieldError id={errorId}>{errorText}</FieldError>
	{/if}
	{#if name !== undefined}
		<input type="hidden" {name} value={value ?? ''} />
	{/if}
</Field>
