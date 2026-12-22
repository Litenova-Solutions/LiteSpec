<script lang="ts">
	import WorkbenchPage, { type WorkbenchContract, type WorkbenchPageLabels, type WorkbenchRecord, type WorkbenchRefusal } from '#blocks/WorkbenchPage.svelte';
	import type { FormValues } from '#blocks/template-helpers.js';
	import DocumentViewer from '#blocks/DocumentViewer.svelte';
	import { documentLabels, receipt } from './DetailExpense.svelte';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const approveCommand = 'use-case/spending.approve-expense';
	const refuseCommand = 'use-case/spending.refuse-expense';

	// The seeded expense: the three scalar fields the Claimwick read query of the expense record returns.
	const record: WorkbenchRecord = {
		expenseId: 'EXP-1042',
		description: 'Client lunch, Lisbon',
		state: 'submitted'
	};

	// The workbench block of claimwick-app.expense-decision, as the generated screen contract states it.
	// The gallery adds error to the states, because a read that fails draws it.
	const contract: WorkbenchContract = {
		workbench: {
			facts: [
				{ name: 'expenseId', kind: 'id' },
				{ name: 'description', kind: 'text' },
				{ name: 'state', kind: 'text' }
			],
			decisions: [
				{
					command: approveCommand,
					fields: [{ name: 'expense', kind: 'id', required: true, identifies: 'aggregate/spending.expense' }]
				},
				{
					command: refuseCommand,
					fields: [
						{ name: 'expense', kind: 'id', required: true, identifies: 'aggregate/spending.expense' },
						{ name: 'reason', kind: 'text', required: true }
					]
				}
			]
		},
		states: ['loading', 'not-found', 'refused', 'error']
	};

	const labels: WorkbenchPageLabels = {
		title: 'Expense decision',
		description: 'Check the expense and its facts, then approve it or refuse it.',
		back: 'Back to expenses',
		factsLabel: 'Expense facts',
		decisionLabel: 'Decision',
		facts: { expenseId: 'Expense ID', description: 'Description', state: 'State' },
		statusFact: 'state',
		choices: {
			state: { draft: 'Draft', submitted: 'Submitted', approved: 'Approved', refused: 'Refused', reimbursed: 'Reimbursed' }
		},
		tones: {
			state: { draft: 'neutral', submitted: 'info', approved: 'positive', refused: 'destructive', reimbursed: 'positive' }
		},
		fields: {
			expense: { label: 'Expense' },
			reason: { label: 'Reason', hint: 'Why the expense is refused. The employee reads this reason.' }
		},
		decisions: {
			[approveCommand]: {
				label: 'Approve',
				sentence: 'Approving the expense sends it on for reimbursement.'
			},
			[refuseCommand]: {
				label: 'Refuse',
				sentence: 'Refusing the expense returns it to the employee with your reason.'
			}
		},
		submitting: 'Sending the decision',
		errorSummaryTitle: 'There is a problem with this decision',
		leave: {
			title: 'Leave without deciding?',
			description: 'The reason on this page is not saved, and it is lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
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

	// The approve decision names the expense it decides, so the one expense the page holds is its only option.
	const expenseOptions = [{ value: 'EXP-1042', label: 'EXP-1042, Client lunch, Lisbon' }];

	let values = $state<Record<string, FormValues>>({
		[approveCommand]: { expense: 'EXP-1042' },
		[refuseCommand]: { expense: 'EXP-1042', reason: '' }
	});

	// The refusal the refuse rule gives, beside the reason field the rule governs.
	const refusal = $derived<WorkbenchRefusal | undefined>(
		stateProp === 'refused'
			? {
					command: refuseCommand,
					field: 'reason',
					text: 'A refusal needs a reason the employee can read. Write why the expense is refused, then refuse again.'
				}
			: undefined
	);
</script>

<WorkbenchPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	record={stateProp === 'error' ? null : record}
	bind:values
	{refusal}
	decision={stateProp === 'refused' ? refuseCommand : undefined}
	state={stateProp}
	options={{ expense: expenseOptions }}
	backHref="#expenses"
	onDecide={() => undefined}
>
	{#snippet documentBody()}
		<DocumentViewer document={receipt} labels={documentLabels} />
	{/snippet}
</WorkbenchPage>
