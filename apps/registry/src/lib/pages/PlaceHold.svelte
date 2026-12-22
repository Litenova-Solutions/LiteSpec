<script lang="ts">
	import WizardPage, { type WizardContract, type WizardPageLabels, type WizardPageStep, type WizardRefusal } from '#blocks/WizardPage.svelte';
	import type { FormValues, TemplateCommand } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The form the place-hold screen submits: the caller inputs of place-hold, in record order.
	// The reader comes from verified claims, so the reader is not a field.
	const contract: WizardContract = {
		form: {
			command: 'use-case/lending.place-hold',
			fields: [{ name: 'copyId', kind: 'id', required: true, identifies: 'aggregate/lending.copy' }]
		},
		states: ['refused', 'error', 'submitting']
	};

	// Two steps: choose the copy, then review the hold before it is placed. The review is the last step.
	const steps: WizardPageStep[] = [
		{ id: 'copy', label: 'Choose the copy', fields: ['copyId'] },
		{ id: 'review', label: 'Review the hold', fields: [] }
	];

	const labels: WizardPageLabels = {
		title: 'Place a hold',
		description: 'Hold a copy that another reader has on loan. The hold waits until the copy comes back.',
		back: 'Back to loans',
		previous: 'Back',
		next: 'Continue',
		progress: 'Hold progress',
		fields: {
			copyId: { label: 'Copy', hint: 'The lent copy you want to hold.', placeholder: 'Choose a copy' }
		},
		review: {
			heading: 'Check the hold',
			yes: 'Yes',
			no: 'No',
			change: (label) => `Change ${label.toLowerCase()}`
		},
		submit: 'Place hold',
		submitting: 'Placing hold',
		required: (label) => `${label} is required`,
		invalid: (label) => `${label} is not in the right form`,
		errorSummaryTitle: 'There is a problem with this hold',
		leave: {
			title: 'Leave without placing the hold?',
			description: 'The copy you chose is not held yet, and the choice is lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			submitting: { title: 'Placing the hold' },
			error: {
				title: 'The hold could not be placed',
				description: 'Your choice is still here. Place the hold again.'
			}
		}
	};

	const commands: TemplateCommand[] = [{ id: 'use-case/lending.list-loans', label: 'Cancel', href: '#loans' }];

	// The lent copies the reader can hold, by copy id.
	const copies = [
		{ value: 'COPY-0412', label: 'Field Guide to Birds, copy 2' },
		{ value: 'COPY-0418', label: 'Atlas of Coastlines, copy 1' },
		{ value: 'COPY-0425', label: 'Notes on Glass, copy 3' }
	];

	let values = $state<FormValues>({ copyId: '' });

	// The refusal the hold rule gives, beside the copy field the rule governs.
	const refusal = $derived<WizardRefusal | undefined>(
		stateProp === 'refused' ? { field: 'copyId', text: 'You already have a hold waiting for this copy.' } : undefined
	);
</script>

<WizardPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	{steps}
	bind:values
	{refusal}
	state={stateProp}
	{commands}
	options={{ copyId: copies }}
	backHref="#loans"
	onSubmit={() => undefined}
/>
