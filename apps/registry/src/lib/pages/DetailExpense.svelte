<script lang="ts">
	import DetailPage, { type DetailContract, type DetailPageLabels, type DetailRecord } from '#blocks/DetailPage.svelte';
	import type { TemplateCommand } from '#blocks/template-helpers.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The seeded expense: the three scalar fields the Claimwick read query of the expense record returns.
	const record: DetailRecord = {
		expenseId: 'EXP-1042',
		description: 'Client lunch, Lisbon',
		state: 'submitted'
	};

	// The detail contract of claimwick-app.expense-record, as the generated screen contract states it.
	const contract: DetailContract = {
		detail: {
			facts: [
				{ name: 'expenseId', kind: 'id' },
				{ name: 'description', kind: 'text' },
				{ name: 'state', kind: 'text' }
			]
		}
	};

	const labels: DetailPageLabels = {
		title: 'Expense',
		description: 'One expense with its state and the actions that state permits.',
		back: 'Back to expenses',
		retry: 'Try again',
		factsLabel: 'Expense facts',
		activityLabel: 'Activity',
		listLabel: 'Expenses',
		openFullPage: 'Open full page',
		backToList: 'Back to list',
		emptyDetail: 'Select an expense to see its details.',
		titleFact: 'description',
		statusFact: 'state',
		facts: { expenseId: 'Expense ID' },
		choices: {
			state: { draft: 'Draft', submitted: 'Submitted', approved: 'Approved', refused: 'Refused', reimbursed: 'Reimbursed' }
		},
		tones: {
			state: { draft: 'neutral', submitted: 'info', approved: 'positive', refused: 'destructive', reimbursed: 'positive' }
		},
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

	// The commands of the expense record: the use case ids name each control.
	const commands: TemplateCommand[] = [
		{ id: 'use-case/spending.approve-expense', label: 'Approve', primary: true },
		{ id: 'use-case/spending.refuse-expense', label: 'Refuse' }
	];
</script>

<DetailPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	record={stateProp === 'ready' ? record : null}
	state={stateProp}
	{commands}
	backHref="#expenses"
>
	{#snippet documentBody()}
		<Card.Root>
			<Card.Content class="flex min-h-40 items-center justify-center text-sm text-muted-foreground">
				Receipt image
			</Card.Content>
		</Card.Root>
	{/snippet}

	{#snippet activity()}
		<ol class="space-y-3 text-sm">
			<li>Submitted by the employee</li>
			<li>Receipt attached</li>
		</ol>
	{/snippet}
</DetailPage>
