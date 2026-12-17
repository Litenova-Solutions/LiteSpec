<script lang="ts">
	import OutcomePage, { type OutcomeFact, type OutcomePageLabels } from '#blocks/OutcomePage.svelte';
	import type { TemplateCommand } from '#blocks/template-helpers.js';
	import { formatMoney } from '#blocks/value-format.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The reference facts of the submitted expense: the record the expense-record screen shows, EXP-1042.
	const facts: OutcomeFact[] = [
		{ label: 'Expense', value: 'EXP-1042' },
		{ label: 'Description', value: 'Client lunch, Lisbon' },
		{ label: 'Amount', value: formatMoney('48.90', 'EUR', 'code-and-the-currency-s-own-decimals') },
		{ label: 'State', value: 'Submitted' }
	];

	const labels: OutcomePageLabels = {
		title: 'Expense submitted',
		description: 'Your manager will review it. It stays Submitted until a decision is made.',
		tones: { success: 'Submitted', info: 'Information', warning: 'Not found', danger: 'Failed' },
		facts: 'Expense facts',
		states: {
			'not-found': {
				title: 'This expense does not exist',
				description: 'It may have been erased. Go back to the expense list.'
			},
			error: {
				title: 'The expense could not be loaded',
				description: 'Reload the page to try again.'
			}
		}
	};

	// The next commands of each state. The primary one is marked, and it comes first in the zone.
	const commands = $derived<TemplateCommand[]>(
		stateProp === 'not-found'
			? [{ id: 'use-case/spending.list-expenses', label: 'Back to expenses', href: '#expenses', primary: true }]
			: stateProp === 'error'
				? [
						{ id: 'screen/claimwick-app.expense-submitted', label: 'Try again', href: '#expense-submitted', primary: true },
						{ id: 'use-case/spending.list-expenses', label: 'Back to expenses', href: '#expenses' }
					]
				: [
						{ id: 'screen/claimwick-app.expense-record', label: 'View expense', href: '#detail-expense', primary: true },
						{ id: 'use-case/spending.list-expenses', label: 'Back to expenses', href: '#expenses' }
					]
	);
</script>

<OutcomePage tone="success" {labels} {facts} {commands} state={stateProp} />
