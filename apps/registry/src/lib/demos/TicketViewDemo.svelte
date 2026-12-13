<script lang="ts">
	import TicketView, {
		type TicketViewFact,
		type TicketViewLabels
	} from '#blocks/TicketView.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const english = {
		voidBanner: 'This ticket was cancelled. It is not valid for entry.',
		print: 'Print',
		download: 'Download',
		notice: 'Show this code at the desk. The reservation holds the seat until the end time.',
		receiptNotice: 'Keep this receipt with the expense claim.'
	};

	const dutch = {
		voidBanner: 'Dit ticket is geannuleerd. Het is niet geldig voor toegang.',
		print: 'Afdrukken',
		download: 'Downloaden',
		notice: 'Toon deze code aan de balie. De reservering houdt de plek vast tot het eindtijdstip.',
		receiptNotice: 'Bewaar dit bonnetje bij de declaratie.'
	};

	const copy = $derived(locale.startsWith('nl') ? dutch : english);

	const labels = $derived<TicketViewLabels>({ voidBanner: copy.voidBanner });
	const entryFormats = { money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' } as const;

	const reservationFacts = $derived<TicketViewFact[]>([
		{ label: stress ? 'Reading room, with the long name of the special collections floor' : 'Room', value: 'Reading room 2, level 1', kind: 'text' },
		{ label: 'Starts', value: '2026-12-18T10:00:00+01:00', kind: 'moment' },
		{ label: 'Hold ends', value: '2026-12-18T13:00:00+01:00', kind: 'moment' },
		{ label: 'Member', value: 'Ava Brandt', kind: 'text' }
	]);

	const receiptFacts = $derived<TicketViewFact[]>([
		{ label: 'Merchant', value: 'Hotel Nord, Utrecht', kind: 'text' },
		{ label: 'Paid on', value: '2026-12-10T09:30:00+01:00', kind: 'moment' },
		{ label: 'Amount reimbursed', value: { amount: '48.90', currency: 'EUR' }, kind: 'money' },
		{ label: 'Tax included', value: { amount: '8.10', currency: 'EUR' }, kind: 'money' }
	]);
</script>

<div class="grid gap-6">
	<TicketView
		title={stress ? 'Reading room reservation for the rare book collection of the special floor' : 'Reading room reservation'}
		status={{ label: 'Confirmed', tone: 'positive' }}
		facts={reservationFacts}
		code={{ value: 'RR-2612-4471-0093', label: 'Reference' }}
		{labels}
		{entryFormats}
		state="ready"
	>
		{#snippet codeGraphic()}
			<div role="img" aria-label="Placeholder code graphic" class="flex size-32 items-center justify-center border-2 border-foreground p-2 text-center text-xs text-muted-foreground">Your code graphic</div>
		{/snippet}
		{#snippet notice()}
			<p>{copy.notice}</p>
		{/snippet}
		{#snippet actions()}
			<Button variant="outline" size="sm" onclick={() => window.print()}>{copy.print}</Button>
			<Button variant="outline" size="sm" href="#ticket-download">{copy.download}</Button>
		{/snippet}
	</TicketView>

	<TicketView
		title="Reading room reservation, cancelled"
		status={{ label: 'Cancelled', tone: 'destructive' }}
		facts={reservationFacts}
		code={{ value: 'RR-2612-4471-0094', label: 'Reference' }}
		{labels}
		{entryFormats}
		state="void"
	>
		{#snippet codeGraphic()}
			<div role="img" aria-label="Placeholder code graphic" class="flex size-32 items-center justify-center border-2 border-foreground p-2 text-center text-xs text-muted-foreground">Your code graphic</div>
		{/snippet}
	</TicketView>

	<TicketView
		title="Reading room reservation, used"
		status={{ label: 'Used', tone: 'neutral' }}
		facts={reservationFacts}
		code={{ value: 'RR-2612-4471-0095', label: 'Reference' }}
		{labels}
		{entryFormats}
		state="used"
	>
		{#snippet codeGraphic()}
			<div role="img" aria-label="Placeholder code graphic" class="flex size-32 items-center justify-center border-2 border-foreground p-2 text-center text-xs text-muted-foreground">Your code graphic</div>
		{/snippet}
	</TicketView>

	<TicketView
		title="Expense receipt"
		status={{ label: 'Reimbursed', tone: 'positive' }}
		facts={receiptFacts}
		code={{ value: 'EX-2612-0318-7742', label: 'Claim reference' }}
		{labels}
		{entryFormats}
	>
		{#snippet notice()}
			<p>{copy.receiptNotice}</p>
		{/snippet}
	</TicketView>
</div>
