<script lang="ts">
	import Money, { type MoneyLabels } from '#blocks/Money.svelte';
	import MoneyInput, { type MoneyInputLabels } from '#blocks/MoneyInput.svelte';
	import { moneyPatterns, type Money as MoneyValue } from '#blocks/value-format.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const amounts = $derived<{ label: string; value: MoneyValue | null }[]>([
		{ label: 'Amount', value: { amount: '48.90', currency: 'EUR' } },
		{ label: 'Whole amount', value: { amount: '1200', currency: 'JPY' } },
		{ label: 'Negative', value: { amount: '-12.50', currency: 'USD' } },
		{ label: 'Zero with a minus', value: { amount: '-0.00', currency: 'USD' } },
		{ label: 'No amount', value: null },
		{
			label: stress ? 'Total of every approved line on the travel claim, in its exact digits' : 'Long amount',
			value: { amount: '1234567890.25', currency: 'KWD' }
		}
	]);

	const displayLabels: MoneyLabels = { none: 'No amount' };
	const inputLabels = $derived<MoneyInputLabels>(
		locale === 'nl'
			? {
					empty: 'Vul een bedrag in.',
					invalid: 'Vul een bedrag in zoals 12,50, met cijfers en een decimaalteken.',
					'too-many-decimals': 'Gebruik niet meer decimalen dan de valuta heeft.',
					negative: 'Negatieve bedragen zijn hier niet toegestaan.'
				}
			: {
					empty: 'Enter an amount.',
					invalid: 'Enter an amount such as 12.50, with digits and one decimal separator.',
					'too-many-decimals': 'Enter no more decimals than the currency has.',
					negative: 'Negative amounts are not allowed here.'
				}
	);

	let usd = $state<string | null>(null);
	let yen = $state<string | null>('1200');
	let dinar = $state<string | null>('1.234');
	let disabledValue = $state<string | null>('7.00');
	let errorValue = $state<string | null>(null);
	let dutchValue = $state<string | null>('1234.50');
	let changed = $state('');
</script>

<div class="max-w-xl space-y-8">
	<section class="space-y-3" aria-labelledby="money-display-heading">
		<h2 id="money-display-heading" class="text-sm font-semibold">Display</h2>
		{#each moneyPatterns as pattern (pattern)}
			<div class="space-y-2">
				<p class="font-mono text-xs break-all text-muted-foreground">{pattern}</p>
				<dl class="grid grid-cols-[minmax(0,1fr)] gap-2">
					{#each amounts as row (row.label)}
						<div class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
							<dt class="min-w-0 text-muted-foreground">{row.label}</dt>
							<dd class="min-w-0">
								<Money value={row.value} {pattern} labels={displayLabels} />
							</dd>
						</div>
					{/each}
				</dl>
			</div>
		{/each}
		<div class="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 border-t pt-2">
			<span class="text-muted-foreground">Column total</span>
			<Money value={{ amount: '60.40', currency: 'USD' }} pattern="code-and-decimals-with-the-column-totals-at-the-foot" emphasis="total" labels={displayLabels} />
		</div>
	</section>

	<section class="space-y-5" aria-labelledby="money-input-heading">
		<h2 id="money-input-heading" class="text-sm font-semibold">Input</h2>

		<MoneyInput
			label={stress ? 'Amount claimed for the travel, meals and lodging of the whole trip' : 'Amount in US dollars'}
			currency="USD"
			bind:value={usd}
			description="Two decimals at most."
			labels={inputLabels}
			id="demo-money-usd"
			name="usd"
			onChange={(amount) => (changed = amount ?? 'cleared')}
		/>
		<p class="text-sm text-muted-foreground" aria-live="polite">
			USD amount: <span class="font-mono text-foreground">{usd ?? '(none)'}</span>
			{#if changed !== ''}<span class="ms-2">Last change: {changed}</span>{/if}
		</p>

		<MoneyInput label="Amount in yen" currency="JPY" bind:value={yen} labels={inputLabels} id="demo-money-jpy" />

		<MoneyInput label="Amount in dinars" currency="KWD" bind:value={dinar} labels={inputLabels} id="demo-money-kwd" />

		<MoneyInput
			label="Amount in Dutch format"
			currency="EUR"
			bind:value={dutchValue}
			locale="nl-NL"
			description="Decimal comma, point for thousands."
			labels={inputLabels}
			id="demo-money-nl"
		/>

		<MoneyInput
			label="Refund, negatives allowed"
			currency="USD"
			bind:value={errorValue}
			allowNegative
			labels={inputLabels}
			id="demo-money-negative"
		/>

		<MoneyInput
			label="Amount with an error from the form"
			currency="USD"
			value="7.00"
			error="The approver has already paid this amount."
			labels={inputLabels}
			id="demo-money-caller-error"
		/>

		<MoneyInput label="Amount, read only in this form" currency="USD" bind:value={disabledValue} disabled labels={inputLabels} id="demo-money-disabled" />
	</section>
</div>
