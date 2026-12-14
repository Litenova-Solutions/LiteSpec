<script lang="ts" module>
	// Words the item draws. The consumer supplies them localized.
	export type MoneyLabels = {
		// Accessible name of a missing amount, drawn as a dash.
		none: string;
	};
</script>

<script lang="ts">
	import { cn } from '#lib/utils.js';
	import { formatMoney, moneyToneOf, type Money, type MoneyPattern } from './value-format.js';

	let {
		value,
		pattern,
		locale = undefined,
		emphasis = 'default',
		align = 'end',
		labels,
		class: className = ''
	}: {
		// The amount and its currency, or null for no amount.
		value: Money | null;
		// The entry point's money pattern. It decides the code, the decimals and the sign.
		pattern: MoneyPattern;
		// Locale whose grouping and decimal separators the amount carries. Without one, the English separators draw.
		locale?: string | undefined;
		// Total draws the amount in a semibold weight, for the foot of a column or a summary.
		emphasis?: 'default' | 'total' | undefined;
		// Inline alignment of the amount. Defaults to the end edge.
		align?: 'start' | 'end' | undefined;
		labels: MoneyLabels;
		class?: string | undefined;
	} = $props();

	const text = $derived(value === null ? '' : formatMoney(value.amount, value.currency, pattern, locale));
	const tone = $derived(value === null ? 'neutral' : moneyToneOf(value.amount, pattern));
</script>

{#if value === null}
	<span class={cn('whitespace-nowrap', align === 'start' ? 'text-start' : 'text-end', className)}>
		<span class="sr-only">{labels.none}</span>
		<span aria-hidden="true">&mdash;</span>
	</span>
{:else}
	<span
		class={cn(
			'tabular-nums sm:whitespace-nowrap',
			align === 'start' ? 'text-start' : 'text-end',
			emphasis === 'total' && 'font-semibold',
			tone === 'negative' && 'text-destructive',
			className
		)}>{text}</span
	>
{/if}
