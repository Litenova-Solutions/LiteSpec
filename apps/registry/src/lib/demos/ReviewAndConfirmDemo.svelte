<script lang="ts">
	import ReviewAndConfirm, { type ReviewAndConfirmLabels } from '#blocks/ReviewAndConfirm.svelte';
	import type { ReviewSection, ReviewState } from '#blocks/review-and-confirm-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const nl = $derived(locale === 'nl');
	let current = $state<ReviewState>('ready');
	let confirmed = $state(0);
	let changed = $state('');

	const labels = $derived<ReviewAndConfirmLabels>(
		nl
			? {
					heading: 'Controleer uw declaratie',
					intro: 'Controleer de antwoorden voordat u de declaratie verstuurt.',
					pendingConfirm: 'Bezig met versturen',
					changeLabel: (factLabel) => `Wijzig ${factLabel}`,
					alertTitle: 'Er is een probleem',
					error: 'De declaratie kon niet worden gecontroleerd. Probeer het later opnieuw.'
				}
			: {
					heading: 'Check your expense',
					intro: 'Check your answers before you submit the expense.',
					pendingConfirm: 'Submitting',
					changeLabel: (factLabel) => `Change ${factLabel}`,
					alertTitle: 'There is a problem',
					error: 'The expense could not be checked. Try again later.'
				}
	);

	const longDescription = $derived(
		stress
			? 'Team dinner with the regional sales group after the quarterly review, including drinks for six guests and the taxi back to the hotel, split between the two invoices kept by the reception desk'
			: 'Team dinner after the review'
	);

	// Three sections: one with money and a moment, one with a file and one with no answers, which draws nothing.
	const sections = $derived<ReviewSection[]>([
		{
			id: 'expense',
			title: nl ? 'Declaratie' : 'Expense',
			facts: [
				{
					name: 'description',
					kind: 'text',
					label: nl ? 'Omschrijving' : 'Description',
					value: longDescription,
					changeHref: '#description'
				},
				{
					name: 'amount',
					kind: 'money',
					label: nl ? 'Bedrag' : 'Amount',
					value: { amount: '48.90', currency: 'EUR' },
					changeHref: '#amount'
				},
				{
					name: 'spentOn',
					kind: 'date',
					label: nl ? 'Datum van uitgave' : 'Date spent',
					value: '2026-12-10'
				}
			]
		},
		{
			id: 'receipt',
			title: nl ? 'Bonnetje' : 'Receipt',
			facts: [
				{
					name: 'receipt',
					kind: 'text',
					label: nl ? 'Bestand' : 'File',
					value: 'dinner-receipt-2026-12-10.pdf',
					onChange: () => {}
				}
			]
		},
		{
			id: 'payment',
			title: nl ? 'Uitbetaling' : 'Payment',
			facts: [
				{
					name: 'account',
					kind: 'text',
					label: nl ? 'Rekening' : 'Account',
					value: 'NL91 ABNA 0417 1643 00',
					changeHref: '#account'
				},
				{
					name: 'submittedAt',
					kind: 'date-time',
					label: nl ? 'Verstuurd op' : 'Submitted',
					value: '2026-12-13T09:30:00+01:00'
				}
			]
		},
		{ id: 'notes', title: nl ? 'Opmerkingen' : 'Notes', facts: [] }
	]);

	const states: { id: ReviewState; label: string }[] = $derived(
		nl
			? [
					{ id: 'ready', label: 'Klaar' },
					{ id: 'pending', label: 'Bezig' },
					{ id: 'refused', label: 'Geweigerd' },
					{ id: 'error', label: 'Fout' }
				]
			: [
					{ id: 'ready', label: 'Ready' },
					{ id: 'pending', label: 'Pending' },
					{ id: 'refused', label: 'Refused' },
					{ id: 'error', label: 'Error' }
				]
	);

	const refusal = $derived(
		stress
			? {
					code: 'receipt-required',
					message: nl
						? 'Declaraties boven EUR 25,00 hebben een bonnetje nodig dat de hele reis en elke post op de bon laat zien'
						: 'Expenses above EUR 25.00 need a receipt that shows the whole trip and every item on the bill'
				}
			: { code: 'receipt-required', message: nl ? 'Voeg een bonnetje toe' : 'Attach a receipt' }
	);

	// The demo's confirm runs for a moment, so a second press during it is held.
	function confirm(): Promise<void> {
		current = 'pending';
		return new Promise((resolve) => {
			setTimeout(() => {
				confirmed += 1;
				current = 'ready';
				resolve();
			}, 400);
		});
	}
</script>

<div class="flex flex-wrap items-center gap-2">
	{#each states as entry (entry.id)}
		<Button size="sm" variant={current === entry.id ? 'default' : 'outline'} aria-pressed={current === entry.id} onclick={() => (current = entry.id)}>
			{entry.label}
		</Button>
	{/each}
</div>

<div class="mt-3 w-full max-w-form-body min-w-0">
	<ReviewAndConfirm
		{sections}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		{labels}
		state={current}
		refusal={current === 'refused' ? refusal : undefined}
		confirm={{ id: 'submit-expense', label: nl ? 'Declaratie versturen' : 'Submit expense', primary: true }}
		back={{ id: 'back-to-receipt', label: nl ? 'Terug' : 'Back', onclick: () => (changed = 'Back pressed') }}
		declaration={nl ? 'Ik bevestig dat de gegevens juist zijn.' : 'I confirm these details are correct.'}
		onChange={(name) => (changed = `${name} change pressed`)}
		onConfirm={confirm}
	/>
</div>

<p class="mt-3 text-sm" aria-live="polite">{nl ? 'Bevestigd' : 'Confirmed'}: {confirmed}</p>
{#if changed !== ''}
	<p class="text-sm" aria-live="polite">{changed}</p>
{/if}
