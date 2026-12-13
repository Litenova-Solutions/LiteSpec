<script lang="ts">
	import OutcomePage, { type OutcomeFact, type OutcomePageLabels, type OutcomeTone } from '#blocks/OutcomePage.svelte';
	import type { TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const facts = $derived<OutcomeFact[]>([
		{ label: 'Expense', value: 'EXP-1042' },
		{ label: 'Amount', value: 'EUR 48.90' },
		{ label: 'State', value: stress ? 'Submitted, waiting for a decision from the regional approver of the finance team' : 'Submitted' }
	]);

	const labels = $derived<OutcomePageLabels>({
		title: stress ? 'The expense for the client lunch in Lisbon with every attendee was submitted for approval' : 'Expense submitted',
		description: stress
			? 'Your manager and the finance team will review it. It stays Submitted until a decision is made, and you get a message when it is.'
			: 'Your manager will review it. It stays Submitted until a decision is made.',
		tones: { success: 'Submitted', info: 'Information', warning: 'Not found', danger: 'Failed' },
		facts: 'Expense facts',
		states: {
			loading: { title: 'Loading the expense' },
			'not-found': { title: 'This expense does not exist', description: 'It may have been erased. Go back to the expense list.' },
			error: { title: 'The expense could not be loaded', description: 'Reload the page to try again.' }
		}
	});

	const commands: TemplateCommand[] = [
		{ id: 'screen/claimwick-app.expense-record', label: 'View expense', href: '#expense-record', primary: true },
		{ id: 'use-case/spending.list-expenses', label: 'Back to expenses', href: '#expenses' },
		{ id: 'use-case/spending.submit-expense', label: 'New expense', href: '#new-expense' }
	];

	const states: readonly TemplateState[] = ['ready', 'loading', 'not-found', 'error'];
	const tones: readonly OutcomeTone[] = ['success', 'info', 'warning', 'danger'];
	let chosen = $state<TemplateState>('ready');
	let tone = $state<OutcomeTone>('success');
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
		{#each states as token (token)}
			<Button size="sm" variant={chosen === token ? 'default' : 'outline'} aria-pressed={chosen === token} onclick={() => (chosen = token)}>{token}</Button>
		{/each}
	</div>
	<div class="flex flex-wrap items-center gap-2" aria-label="Demo tone">
		{#each tones as token (token)}
			<Button size="sm" variant={tone === token ? 'default' : 'outline'} aria-pressed={tone === token} onclick={() => (tone = token)}>{token}</Button>
		{/each}
	</div>
	<OutcomePage {tone} {labels} {facts} {commands} state={chosen} />
</div>
