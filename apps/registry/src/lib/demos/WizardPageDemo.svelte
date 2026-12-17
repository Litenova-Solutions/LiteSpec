<script lang="ts">
	import WizardPage, { type WizardContract, type WizardPageLabels, type WizardPageStep, type WizardRefusal } from '#blocks/WizardPage.svelte';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// The fields of the command, in record order. Each step asks some of them.
	const fields: FormField[] = [
		{ name: 'title', kind: 'text', required: true },
		{ name: 'amount', kind: 'decimal', required: true },
		{ name: 'owner', kind: 'id', required: false, identifies: 'actor/employee' },
		{ name: 'email', kind: 'email', required: true },
		{ name: 'priority', kind: 'choice', required: false, choices: ['low', 'normal', 'high'] },
		{ name: 'agreed', kind: 'boolean', required: false },
		{ name: 'dueDate', kind: 'date', required: false }
	];

	const contract: WizardContract = {
		form: { command: 'demo.create-request', fields },
		states: ['ready', 'loading', 'submitting', 'refused', 'error', 'forbidden']
	};

	const owners = [
		{ value: 'EMP-101', label: 'Ava Brandt' },
		{ value: 'EMP-102', label: 'Jonas Reyes' },
		{ value: 'EMP-103', label: 'Mina Okafor' }
	];

	// The steps in order. The last one is the review that the final command follows.
	const steps = $derived<WizardPageStep[]>([
		{
			id: 'details',
			label: stress ? 'Project details and the workspace the request belongs to' : 'Request details',
			fields: ['title', 'amount', 'priority', 'agreed', 'dueDate']
		},
		{ id: 'owner', label: 'Owner and contact', fields: ['owner', 'email'] },
		{ id: 'review', label: 'Review and send', fields: [] }
	]);

	const labels = $derived<WizardPageLabels>({
		title: stress ? 'Create a request with every answer checked before it is sent' : 'Create a request',
		description: 'Complete each step, then check the answers and send the request.',
		back: 'Back to requests',
		previous: 'Back',
		next: 'Next',
		progress: 'Request progress',
		fields: {
			title: { label: 'Request title', hint: 'A short name for the request.' },
			amount: { label: 'Amount', hint: 'Decimal text, without a currency sign.' },
			owner: { label: 'Owner', hint: 'The employee who answers for the request.' },
			email: { label: 'Work email', placeholder: 'name@example.com' },
			priority: { label: 'Priority', choices: { low: 'Low', normal: 'Normal', high: 'High' } },
			agreed: { label: 'I confirm the details are correct' },
			dueDate: { label: 'Due date' }
		},
		review: {
			heading: 'Check your answers',
			yes: 'Yes',
			no: 'No',
			change: (label) => `Change ${label.toLowerCase()}`
		},
		submit: 'Send request',
		submitting: 'Sending request',
		required: (label) => `${label} is required`,
		invalid: (label) => `${label} is not in the right form`,
		errorSummaryTitle: 'There is a problem with this request',
		leave: {
			title: 'Leave without sending?',
			description: 'The answers on this page are not saved, and they are lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			loading: { title: 'Loading the request' },
			submitting: { title: 'Sending the request' },
			error: {
				title: 'The request could not be sent',
				description: 'Every answer is still here. Send the request again.'
			},
			forbidden: { title: 'Not available', description: 'You cannot send requests for this account.' }
		}
	});

	const commands: TemplateCommand[] = [{ id: 'cancel-request', label: 'Cancel', href: '#cancel-request' }];

	const states: readonly TemplateState[] = ['ready', 'loading', 'submitting', 'refused', 'error', 'forbidden'];
	let chosen = $state<TemplateState>('ready');
	let stepId = $state<string | undefined>(undefined);
	let values = $state<FormValues>({
		title: '',
		amount: '',
		owner: '',
		email: '',
		priority: '',
		agreed: false,
		dueDate: ''
	});
	let status = $state('');

	const refusal = $derived<WizardRefusal | undefined>(
		chosen === 'refused' ? { field: 'amount', text: 'Requests above EUR 25.00 need a receipt. Attach it, then send again.' } : undefined
	);

	function onSubmit(): void {
		status = 'Request sent. The answers are still in the form for this demo.';
	}
</script>

<div class="flex flex-wrap items-center gap-2" aria-label="Demo state">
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
	<WizardPage
		{contract}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
		{labels}
		{steps}
		bind:values
		bind:stepId
		{refusal}
		state={chosen}
		{commands}
		options={{ owner: owners }}
		backHref="#requests"
		{onSubmit}
	/>
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
