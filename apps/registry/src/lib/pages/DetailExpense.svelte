<script lang="ts" module>
	// A receipt image as a data URL, so the page needs no network. ExpenseDecision draws the same receipt.
	import type { DocumentViewerDocument, DocumentViewerLabels } from '#blocks/DocumentViewer.svelte';

	export const receiptUrl = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAPAAAACgCAIAAAC9uXYyAAACD0lEQVR4nO3bsW1DMRAFwV+O+69CpSh07EQqgjSOXMzgFUAcNuXz/v0zy+wZf4HZxgnaUhO0pSZoS03QlpqgLTVBW2qCttQEbakJ2lITtKUmaEtN0JaaoC01QVtqgrbUBG2pCdpSE7SlJmhLTdCWmqAtNUFbaoK21ARtqQnaUhO0pfZ8IETQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE3KUtAv+AdjQcNpBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEnxp5DjjAUNpxE0KYImRdCkCJoUQZMiaFIETYqgSRE0KYImRdCkCJoUQZMiaFIETYqgSRE0KYImxZ9CjjMWNJxG0KQImhRBkyJoUgRNiqBJETQpgiZF0KQImhRBkyJoUgRNiqBJETQpgiZF0KQImhR/CjnOWNBwGkGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhSBE2KoEkRNCmCJkXQpAiaFEGTImhS/CnkOGNBw2kETYqgSRE0KYImRdCkCJoUQZMiaFIEfb2fnJVrCPp60/ntt3INQV9vOr/9Vq4h6OtN57ffyjUEfb3p/PZbuYagrzed334r1xA0KYImRdCkCJoUQZMiaFIETYqgSRE0KYImRdCkCJoUQZMiaFK+x1xIINLAGikAAAAASUVORK5CYII=';

	export const receipt: DocumentViewerDocument = {
		name: 'receipt-lisbon.png',
		mediaType: 'image/png',
		url: receiptUrl,
		sizeBytes: 781
	};

	export const documentLabels: DocumentViewerLabels = {
		title: 'Receipt',
		open: 'Open receipt',
		download: 'Download',
		zoomIn: 'Zoom in',
		zoomOut: 'Zoom out',
		fit: 'Fit to frame',
		loading: 'Loading the receipt',
		none: { title: 'No receipt', description: 'Attach a receipt to this expense.' },
		unavailable: { title: 'The receipt cannot be shown', description: 'Try again, or open the file.', retry: 'Try again' },
		fallback: { pdf: 'This browser cannot show the PDF. Open it instead.', file: 'This file has no preview. Open it to see its contents.' },
		units: { bytes: 'bytes', kilobytes: 'KB', megabytes: 'MB', gigabytes: 'GB' }
	};
</script>

<script lang="ts">
	import DetailPage, { type DetailContract, type DetailPageLabels, type DetailRecord } from '#blocks/DetailPage.svelte';
	import DocumentViewer from '#blocks/DocumentViewer.svelte';
	import Timeline, { type TimelineEntry, type TimelineLabels } from '#blocks/Timeline.svelte';
	import type { TemplateCommand } from '#blocks/template-helpers.js';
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

	// The activity of the expense, newest first. The timeline draws the entries as they are.
	const activityEntries: TimelineEntry[] = [
		{ id: 'activity-2', at: '2026-11-03T14:20:00+01:00', actor: 'Ava Brandt', title: 'Submitted', tone: 'info' },
		{ id: 'activity-1', at: '2026-11-03T09:12:00+01:00', actor: 'Ava Brandt', title: 'Receipt attached', tone: 'neutral' }
	];

	const timelineLabels: TimelineLabels = {
		title: 'Activity',
		order: { 'newest-first': 'Newest first', 'oldest-first': 'Oldest first' },
		tones: { neutral: 'Neutral', info: 'Info', positive: 'Done', caution: 'Attention', destructive: 'Failed' },
		empty: { title: 'No activity yet', description: 'Changes to this expense appear here.' },
		error: { title: 'Activity did not load', description: 'Try again in a moment.', retry: 'Try again' },
		loading: 'Loading activity',
		more: 'Show earlier activity',
		by: (actor) => `by ${actor}`
	};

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
		<DocumentViewer document={receipt} labels={documentLabels} />
	{/snippet}

	{#snippet activity()}
		<Timeline
			entries={activityEntries}
			momentPattern="one-form-per-table-with-the-zone-stated-once"
			labels={timelineLabels}
		/>
	{/snippet}
</DetailPage>
