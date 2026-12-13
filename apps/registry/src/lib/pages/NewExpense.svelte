<script lang="ts">
	import FormPage, { type FormContract, type FormPageLabels } from '#blocks/FormPage.svelte';
	import type { FormRefusal } from '#blocks/template-helpers.js';
	import type { FormValues, TemplateCommand } from '#blocks/template-helpers.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The form the new-expense screen submits: the caller inputs of submit-expense, in record order.
	// The expense identifier is minted by the app, and the employee comes from verified claims, so neither is a field.
	const contract: FormContract = {
		form: {
			command: 'use-case/spending.submit-expense',
			fields: [
				{ name: 'amount', kind: 'decimal', required: true },
				{ name: 'currency', kind: 'text', required: true },
				{ name: 'description', kind: 'text', required: true },
				{ name: 'receipt', kind: 'id', required: false, identifies: 'aggregate/spending.receipt' }
			]
		},
		states: ['submitting', 'refused', 'error']
	};

	const labels: FormPageLabels = {
		title: 'New expense',
		description: 'Claim a work expense and attach its receipt.',
		back: 'Back to expenses',
		fields: {
			description: { label: 'Description', hint: 'What the expense was for.' },
			amount: { label: 'Amount', hint: 'Decimal text, such as 48.90.' },
			currency: { label: 'Currency', hint: 'The three-letter ISO 4217 code, such as EUR.' },
			receipt: { label: 'Receipt', hint: 'The receipt for this expense.', placeholder: 'Choose a receipt' }
		},
		submit: 'Submit expense',
		submitting: 'Submitting expense',
		required: (label) => `${label} is required`,
		invalid: (label) => `${label} is not in the right form`,
		errorSummaryTitle: 'There is a problem with this expense',
		leave: {
			title: 'Leave without submitting?',
			description: 'The entries on this page are not saved, and they are lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			submitting: { title: 'Submitting the expense' },
			error: {
				title: 'The expense could not be submitted',
				description: 'Every entry is still here. Submit the expense again.'
			}
		}
	};

	const commands: TemplateCommand[] = [{ id: 'use-case/spending.list-expenses', label: 'Back to expenses', href: '#expenses' }];

	const receipts = [
		{ value: 'RCT-2001', label: 'Train ticket, 48.90 EUR' },
		{ value: 'RCT-2002', label: 'Hotel, two nights' }
	];

	let values = $state<FormValues>({ description: '', amount: '', currency: 'EUR', receipt: '' });

	// The refusal the submit rule gives, beside the receipt field the rule governs.
	const refusal = $derived<FormRefusal | undefined>(
		stateProp === 'refused' ? { field: 'receipt', text: 'An expense above EUR 25.00 needs its receipt. Attach the receipt for this expense, then submit again.' } : undefined
	);
</script>

<FormPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
	{labels}
	bind:values
	{refusal}
	state={stateProp}
	{commands}
	options={{ receipt: receipts }}
	onSubmit={() => undefined}
/>
