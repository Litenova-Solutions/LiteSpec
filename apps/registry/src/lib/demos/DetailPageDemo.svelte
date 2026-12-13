<script lang="ts">
	import DetailPage, { type DetailContract, type DetailPageLabels, type DetailRecord } from '#blocks/DetailPage.svelte';
	import type { TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// Demo data: the expense record of the Claimwick read query, which returns the id, the description and the state.
	const expenses: DetailRecord[] = [
		{ expenseId: 'EXP-1042', description: 'Client lunch, Lisbon', state: 'submitted' },
		{ expenseId: 'EXP-1043', description: 'Train to Porto', state: 'approved' },
		{ expenseId: 'EXP-1044', description: 'Hotel, Porto (two nights)', state: 'draft' }
	];

	const longDescription =
		'Hotel, Porto (two nights) for the regional audit visit, including the late checkout and the parking for the team car';

	const first = $derived<DetailRecord>({ ...(expenses[0] ?? {}), ...(stress ? { description: longDescription } : {}) });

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
			forbidden: {
				title: 'Not available',
				description: 'You cannot see this expense.'
			},
			error: {
				title: 'The expense could not be loaded',
				description: 'Try again in a moment.'
			},
			refused: {
				title: 'Approval refused',
				description: 'A manager cannot approve an expense they submitted.'
			}
		}
	};

	const states: readonly TemplateState[] = ['ready', 'loading', 'not-found', 'forbidden', 'error', 'refused'];
	let chosen = $state<TemplateState>('ready');
	let view = $state<'page' | 'master'>('page');
	let selectedId = $state('EXP-1042');
	let narrowView = $state<'list' | 'detail'>('list');
	let status = $state('');

	const selected = $derived(expenses.find((expense) => expense.expenseId === selectedId) ?? null);
	const withoutRecord = $derived(chosen === 'loading' || chosen === 'not-found' || chosen === 'forbidden' || chosen === 'error');
	const record = $derived<DetailRecord | null>(
		withoutRecord ? null : view === 'master' ? selected : first
	);

	const commands: TemplateCommand[] = [
		{
			id: 'use-case/spending.approve-expense',
			label: 'Approve',
			primary: true,
			onclick: () => (status = 'Approved in this demo.')
		},
		{
			id: 'use-case/spending.refuse-expense',
			label: 'Refuse',
			onclick: () => (status = 'Refused in this demo.')
		}
	];

	function choose(id: string): void {
		selectedId = id;
		narrowView = 'detail';
	}
</script>

	{#snippet masterList()}
		<ul class="space-y-1">
			{#each expenses as expense (expense.expenseId)}
				<li>
					<button
						type="button"
						aria-current={expense.expenseId === selectedId ? 'true' : undefined}
						class={[
							'flex w-full min-w-0 items-center rounded-lg px-3 py-2 text-start',
							expense.expenseId === selectedId ? 'bg-muted font-medium' : 'hover:bg-muted'
						].join(' ')}
						onclick={() => choose(String(expense.expenseId))}
					>
						<span class="block min-w-0 truncate text-sm">{String(expense.description)}</span>
					</button>
				</li>
			{/each}
		</ul>
	{/snippet}

<div class="flex flex-wrap items-center gap-2" aria-label="Demo view">
	<Button size="sm" variant={view === 'page' ? 'default' : 'outline'} aria-pressed={view === 'page'} onclick={() => (view = 'page')}>
		Page
	</Button>
	<Button
		size="sm"
		variant={view === 'master' ? 'default' : 'outline'}
		aria-pressed={view === 'master'}
		onclick={() => (view = 'master')}>Master pane</Button
	>
</div>

<div class="mt-3 flex flex-wrap items-center gap-2" aria-label="Demo state">
	{#each states as token (token)}
		<Button
			size="sm"
			variant={chosen === token ? 'default' : 'outline'}
			aria-pressed={chosen === token}
			onclick={() => (chosen = token)}>{token}</Button
		>
	{/each}
</div>

<div class="mt-3">
	<DetailPage
		{contract}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		{labels}
		{record}
		state={chosen}
		{commands}
		backHref="#expenses"
		onRetry={() => (status = 'Retried in this demo.')}
		detailHref={view === 'master' && selected !== null ? `#${String(selected.expenseId)}` : undefined}
		master={view === "master" ? masterList : undefined}
		bind:narrowView
		onBackToList={() => (status = '')}
	>
		{#snippet documentBody()}
			<div class="flex min-h-40 items-center justify-center rounded-lg border border-dashed p-6 text-sm text-muted-foreground">
				Receipt image
			</div>
		{/snippet}

		{#snippet activity()}
			<ol class="space-y-3 text-sm">
				<li>Submitted by the employee</li>
				<li>Receipt attached</li>
			</ol>
		{/snippet}
	</DetailPage>
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
