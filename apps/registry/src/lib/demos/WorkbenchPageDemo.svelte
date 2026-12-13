<script lang="ts">
	import WorkbenchPage, {
		type WorkbenchContract,
		type WorkbenchPageLabels,
		type WorkbenchRecord,
		type WorkbenchRefusal
	} from '#blocks/WorkbenchPage.svelte';
	import type { FormValues, TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import * as Card from '#lib/components/ui/card/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	const approve = 'demo.approve-request';
	const refuse = 'demo.refuse-request';
	const reopen = 'demo.reopen-request';

	// Two decisions with fields, and one decision with no fields that asks before it runs.
	const contract: WorkbenchContract = {
		workbench: {
			facts: [
				{ name: 'requestId', kind: 'id' },
				{ name: 'description', kind: 'text' },
				{ name: 'amount', kind: 'money' },
				{ name: 'submittedAt', kind: 'date-time' },
				{ name: 'hasReceipt', kind: 'status' },
				{ name: 'state', kind: 'text' }
			],
			decisions: [
				{
					command: approve,
					fields: [
						{ name: 'owner', kind: 'id', required: true, identifies: 'actor/employee' },
						{ name: 'amount', kind: 'money', required: false }
					]
				},
				{
					command: refuse,
					fields: [
						{ name: 'reason', kind: 'choice', required: true, choices: ['receipt-missing', 'over-limit', 'duplicate'] },
						{ name: 'note', kind: 'text', required: false }
					]
				},
				{ command: reopen, fields: [] }
			]
		},
		states: ['loading', 'not-found', 'forbidden', 'refused', 'submitting', 'error']
	};

	const owners = [
		{ value: 'EMP-101', label: 'Ava Brandt' },
		{ value: 'EMP-102', label: 'Jonas Reyes' },
		{ value: 'EMP-103', label: 'Mina Okafor' }
	];

	const description = $derived(
		stress
			? 'Client lunch in Lisbon with the three partners from the Porto office, two of whom joined after the booking was made and need their share split out'
			: 'Client lunch, Lisbon'
	);

	const record = $derived<WorkbenchRecord>({
		requestId: 'REQ-2201',
		description,
		amount: { amount: '86.40', currency: 'EUR' },
		submittedAt: '2026-12-03T09:14:00+01:00',
		hasReceipt: true,
		state: 'submitted'
	});

	const labels = $derived<WorkbenchPageLabels>({
		title: stress ? 'Decide on a request whose description runs to several lines of text' : 'Decide on a request',
		description: 'The facts and the document stay in view while the decision is made.',
		back: 'Back to requests',
		modesLabel: 'Views of the request',
		factsLabel: 'Request facts',
		decisionLabel: 'Decision',
		facts: {
			requestId: 'Request ID',
			description: 'Description',
			amount: 'Amount',
			submittedAt: 'Submitted at',
			hasReceipt: 'Receipt'
		},
		statusFact: 'state',
		choices: {
			state: { submitted: 'Submitted', approved: 'Approved', refused: 'Refused' },
			hasReceipt: { true: 'Receipt attached', false: 'No receipt' }
		},
		tones: { state: { submitted: 'info', approved: 'positive', refused: 'destructive' } },
		fields: {
			owner: { label: 'Owner', hint: 'The employee who answers for the request.' },
			amount: { label: 'Approved amount', hint: 'Decimal text. Leave empty to approve the amount claimed.' },
			reason: {
				label: 'Reason',
				choices: { 'receipt-missing': 'Receipt missing', 'over-limit': 'Over the limit', duplicate: 'Duplicate claim' }
			},
			note: { label: 'Note', hint: 'Shown to the employee with the reason.' }
		},
		moneyParts: { amount: 'Amount', currency: 'Currency' },
		decisions: {
			[approve]: {
				label: 'Approve',
				sentence: 'Approving the request sends it on for reimbursement at the amount you enter.'
			},
			[refuse]: {
				label: 'Refuse',
				sentence: 'Refusing the request returns it to the employee with the reason you choose.'
			},
			[reopen]: {
				label: 'Reopen',
				sentence: 'Reopening the request returns it to the queue of the approver it was first sent to.',
				confirm: {
					title: 'Reopen this request?',
					description: 'The employee sees that it was reopened. The decision made so far is kept in the record.',
					cancel: 'Keep it closed'
				}
			}
		},
		submitting: 'Sending the decision',
		errorSummaryTitle: 'There is a problem with this decision',
		leave: {
			title: 'Leave without deciding?',
			description: 'The entries on this page are not saved, and they are lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			'not-found': { title: 'This request does not exist', description: 'It may have been withdrawn.' },
			forbidden: { title: 'Not available', description: 'You cannot decide requests for this account.' },
			error: {
				title: 'The decision could not be sent',
				description: stress
					? 'The approval service did not answer in time. Every entry is still here; send the decision again when the service is back.'
					: 'Every entry is still here. Send the decision again.'
			}
		}
	});

	// A header command that is not a decision: it opens the audit log and decides nothing.
	const commands: TemplateCommand[] = [{ id: 'demo.open-audit-log', label: 'Audit log', href: '#audit-log' }];

	const modes = [
		{ id: 'receipt', label: 'Receipt' },
		{ id: 'history', label: 'History' }
	];

	const states: readonly TemplateState[] = ['ready', 'loading', 'not-found', 'forbidden', 'refused', 'submitting', 'error'];
	let chosen = $state<TemplateState>('ready');
	let withDocument = $state(true);
	let modeId = $state('receipt');
	let decision = $state<string | undefined>(undefined);
	let status = $state('');

	let values = $state<Record<string, FormValues>>({
		[approve]: { owner: '', amount: '' },
		[refuse]: { reason: '', note: '' },
		[reopen]: {}
	});

	const refusal = $derived<WorkbenchRefusal | undefined>(
		chosen === 'refused'
			? { command: refuse, field: 'reason', text: 'A request over EUR 25.00 needs its receipt. Refuse it for a missing receipt, or ask the employee for one.' }
			: undefined
	);

	function onDecide(command: string, draft: FormValues): void {
		status = `Decision sent: ${command}, with ${Object.keys(draft).length} fields.`;
	}
</script>

<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
	{#each states as token (token)}
		<Button size="sm" variant={chosen === token ? 'default' : 'outline'} aria-pressed={chosen === token} onclick={() => (chosen = token)}
			>{token}</Button
		>
	{/each}
	<Button size="sm" variant={withDocument ? 'default' : 'outline'} aria-pressed={withDocument} onclick={() => (withDocument = !withDocument)}
		>Document</Button
	>
</div>

<div class="mt-3">
	<WorkbenchPage
		{contract}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		{labels}
		{record}
		bind:values
		{refusal}
		bind:decision
		state={chosen}
		{commands}
		options={{ owner: owners }}
		{modes}
		bind:modeId
		backHref="#requests"
		{onDecide}
	>
		{#snippet documentBody()}
			{#if withDocument}
				<Card.Root>
					<Card.Content class="flex min-h-40 items-center justify-center text-sm text-muted-foreground">Receipt image</Card.Content>
				</Card.Root>
			{/if}
		{/snippet}
	</WorkbenchPage>
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
