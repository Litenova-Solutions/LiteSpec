<script lang="ts">
	import WorkbenchPage, { type WorkbenchContract, type WorkbenchPageLabels, type WorkbenchRefusal } from '#blocks/WorkbenchPage.svelte';
	import ReconciliationMatcher, {
		type LedgerEntry,
		type Match,
		type ReconciliationMatcherLabels,
		type StatementLine
	} from '#blocks/ReconciliationMatcher.svelte';
	import { unmatchedOf } from '#blocks/reconciliation-helpers.js';
	import type { FormValues } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';
	import { SEED_LEDGER_ENTRIES, SEED_STATEMENT_LINES } from './seed.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const confirmCommand = 'use-case/reconciliation.confirm-statement';
	const lines: readonly StatementLine[] = SEED_STATEMENT_LINES;
	const entries: readonly LedgerEntry[] = SEED_LEDGER_ENTRIES;

	// The matches the reader made. They are not saved until the reconciliation is confirmed.
	let matches = $state<Match[]>([]);
	let saved = $state<Match[]>([]);
	let attempted = $state(false);
	let values = $state<Record<string, FormValues>>({ [confirmCommand]: { note: '' } });
	let createdFor = $state('');
	let status = $state('');

	const open = $derived(unmatchedOf(lines, entries, matches).lines.length);
	const dirty = $derived(JSON.stringify(matches) !== JSON.stringify(saved));
	// The refusal the confirm rule gives while a line is open, beside the note field it sits next to.
	const refusal = $derived<WorkbenchRefusal | undefined>(
		(stateProp === 'refused' || attempted) && open > 0
			? {
					command: confirmCommand,
					field: 'note',
					text: `${open} statement ${open === 1 ? 'line is' : 'lines are'} not matched. Match each line, then confirm.`
				}
			: undefined
	);

	// The contract the page reads: no record facts, and one decision, the confirmation, with its note field.
	const contract: WorkbenchContract = {
		workbench: {
			facts: [],
			decisions: [{ command: confirmCommand, fields: [{ name: 'note', kind: 'text', required: false }] }]
		},
		states: ['loading', 'refused', 'error']
	};

	const labels: WorkbenchPageLabels = {
		title: 'Reconciliation of the December statement',
		description: 'Match each statement line to the expense entries it settles, then confirm the reconciliation.',
		back: 'Back to statements',
		factsLabel: 'Statement facts',
		decisionLabel: 'Decision',
		facts: {},
		choices: {},
		fields: { note: { label: 'Note', hint: 'Kept with the statement for the audit.' } },
		decisions: {
			[confirmCommand]: {
				label: 'Confirm reconciliation',
				sentence: 'Confirming closes the reconciliation of this statement. Every statement line must be matched first.'
			}
		},
		submitting: 'Confirming the reconciliation',
		errorSummaryTitle: 'The reconciliation cannot be confirmed',
		leave: {
			title: 'Leave without confirming?',
			description: 'The matches on this page are not saved until you confirm, and they are lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			error: { title: 'The statement could not be loaded', description: 'Reload the page to try again.' }
		}
	};

	const matcherLabels: ReconciliationMatcherLabels = {
		caption: 'Reimbursement statement and expense entries',
		lines: 'Statement lines',
		entries: 'Expense entries',
		showLines: 'Statement lines',
		showEntries: 'Expense entries',
		selectedLine: 'Selected line',
		noSelectedLine: 'Select a statement line to see its suggestion.',
		suggested: 'Suggested',
		noSuggestion: 'No entry has this exact amount and currency.',
		matched: 'Matched',
		actions: 'Actions for the selected line',
		accept: 'Accept suggestion',
		match: 'Match selected',
		matchNeedsEntries: 'Select one or more entries to match.',
		matchMixedCurrency: 'The line and the entries have different currencies.',
		matchBlocked: (difference) => `The entries differ from the line by ${difference}.`,
		create: 'Create entry',
		unmatch: 'Unmatch',
		matchedCount: (count) => `${count} lines matched`,
		unmatchedCount: (count) => `${count} lines unmatched`,
		difference: 'Difference',
		differenceMixed: 'Unmatched items in more than one currency.',
		accepted: (reference) => `Accepted the suggestion for ${reference}.`,
		matchedAnnouncement: (reference, count) => `Matched ${reference} to ${count} ${count === 1 ? 'entry' : 'entries'}.`,
		unmatchedAnnouncement: (reference) => `Unmatched ${reference}.`,
		loading: 'Loading the statement.',
		empty: 'Nothing to match.',
		error: 'The statement could not be loaded.',
		none: 'No amount'
	};

	// The page draws the loading, error and refused states itself.
	const pageState = $derived(
		stateProp === 'loading' || stateProp === 'error' || stateProp === 'refused' ? stateProp : 'ready'
	);

	function onDecide(): void {
		if (open > 0) {
			attempted = true;
			return;
		}
		attempted = false;
		saved = $state.snapshot(matches) as Match[];
		status = 'The reconciliation is confirmed.';
	}

	function onCreate(line: StatementLine): void {
		createdFor = line.reference;
	}
</script>

<WorkbenchPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	state={pageState}
	{refusal}
	bind:values
	{onDecide}
	workspaceDirty={dirty}
	backHref="#statements"
>
	{#snippet workspace()}
		<div class="grid gap-3">
			<ReconciliationMatcher
				{lines}
				{entries}
				bind:matches
				labels={matcherLabels}
				moneyPattern="code-and-the-currency-s-own-decimals"
				{onCreate}
			/>
			{#if createdFor !== ''}
				<p class="text-sm" aria-live="polite">Entry drafted for {createdFor}.</p>
			{/if}
			{#if status !== ''}
				<p class="text-sm" aria-live="polite">{status}</p>
			{/if}
		</div>
	{/snippet}
</WorkbenchPage>
