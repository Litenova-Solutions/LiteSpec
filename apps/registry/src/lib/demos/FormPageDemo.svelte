<script lang="ts">
	import FormPage, { type FormContract, type FormPageLabels } from '#blocks/FormPage.svelte';
	import type { FormRefusal } from '#blocks/template-helpers.js';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// One field of every control kind the registry draws, in record order.
	const fields: FormField[] = [
		{ name: 'title', kind: 'text', required: true },
		{ name: 'email', kind: 'email', required: true },
		{ name: 'amount', kind: 'decimal', required: true },
		{ name: 'price', kind: 'money', required: false },
		{ name: 'agreed', kind: 'boolean', required: true },
		{ name: 'dueDate', kind: 'date', required: false },
		{ name: 'sentAt', kind: 'date-time', required: false },
		{ name: 'duration', kind: 'duration', required: false },
		{ name: 'priority', kind: 'choice', required: true, choices: ['low', 'normal', 'high'] },
		{
			name: 'region',
			kind: 'choice',
			required: false,
			choices: ['north', 'south', 'east', 'west', 'central', 'coastal', 'island', 'inland']
		},
		{
			name: 'category',
			kind: 'choice',
			required: false,
			choices: Array.from({ length: 20 }, (_, index) => `category-${index + 1}`)
		},
		{ name: 'channels', kind: 'choice', required: false, multiple: true, choices: ['email', 'phone', 'post', 'chat'] },
		{
			name: 'tags',
			kind: 'choice',
			required: false,
			multiple: true,
			choices: Array.from({ length: 10 }, (_, index) => `tag-${index + 1}`)
		},
		{ name: 'owner', kind: 'id', required: false, identifies: 'actor/employee' },
		{
			name: 'address',
			kind: 'object',
			required: false,
			fields: [
				{ name: 'city', kind: 'text', required: false },
				{ name: 'zip', kind: 'text', required: false }
			]
		},
		{ name: 'lines', kind: 'list', required: false },
		{ name: 'file', kind: 'file', required: false, contentTypes: ['application/pdf'], maxSize: 5_000_000 }
	];

	const contract: FormContract = {
		form: { command: 'demo.submit-form', fields },
		states: ['ready', 'submitting', 'refused', 'error', 'forbidden']
	};

	const owners = [
		{ value: 'EMP-101', label: 'Ava Brandt' },
		{ value: 'EMP-102', label: 'Jonas Reyes' },
		{ value: 'EMP-103', label: 'Mina Okafor' }
	];

	const longLabel = $derived(stress
		? 'Description of the business purpose, with the names of every attendee and the project it supports'
		: 'Business purpose');

	const labels = $derived<FormPageLabels>({
		title: stress ? 'Create a request with every field the request needs' : 'Create a request',
		description: 'One form with every control the page draws, in record order.',
		back: 'Back to requests',
		fields: {
			title: { label: longLabel, hint: 'A short name for the request.' },
			email: { label: 'Work email', placeholder: 'name@example.com' },
			amount: { label: 'Amount', hint: 'Decimal text, without a currency sign.' },
			price: { label: 'Price', hint: 'The amount and its three-letter currency code.' },
			agreed: { label: 'I confirm the details are correct' },
			dueDate: { label: 'Due date' },
			sentAt: { label: 'Sent at' },
			duration: { label: 'Duration', hint: 'Such as PT2H for two hours.' },
			priority: { label: 'Priority', choices: { low: 'Low', normal: 'Normal', high: 'High' } },
			region: { label: 'Region', placeholder: 'Choose a region' },
			category: { label: 'Category' },
			channels: { label: 'Channels', choices: { email: 'Email', phone: 'Phone', post: 'Post', chat: 'Chat' } },
			tags: { label: 'Tags' },
			owner: { label: 'Owner', hint: 'The employee who answers for the request.' },
			address: { label: 'Address' },
			'address.city': { label: 'City' },
			'address.zip': { label: 'Postcode' },
			lines: { label: 'Lines' },
			file: { label: 'Supporting file' }
		},
		moneyParts: { amount: 'Amount', currency: 'Currency' },
		submit: 'Send request',
		submitting: 'Sending request',
		required: (label) => `${label} is required`,
		invalid: (label) => `${label} is not in the right form`,
		errorSummaryTitle: 'There is a problem with this request',
		leave: {
			title: 'Leave without sending?',
			description: 'The entries on this page are not saved, and they are lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			submitting: { title: 'Sending the request' },
			error: {
				title: 'The request could not be sent',
				description: stress
					? 'The request service did not answer in time. Every entry is still here; send the request again when the service is back, or save it for later and try once more tomorrow.'
					: 'Every entry is still here. Send the request again.'
			},
			forbidden: { title: 'Not available', description: 'You cannot send requests for this account.' }
		}
	});

	const commands: TemplateCommand[] = [{ id: 'cancel-request', label: 'Cancel', href: '#cancel-request' }];

	const states: readonly TemplateState[] = ['ready', 'submitting', 'refused', 'error', 'forbidden'];
	let chosen = $state<TemplateState>('ready');
	let values = $state<FormValues>({
		title: '',
		email: '',
		amount: '',
		price: null,
		agreed: false,
		dueDate: '',
		sentAt: '',
		duration: '',
		priority: '',
		region: '',
		category: '',
		channels: [],
		tags: [],
		owner: '',
		'address.city': '',
		'address.zip': '',
		lines: '',
		file: ''
	});
	let form = $state<{ guard: (proceed: () => void) => void; markSaved: () => void } | undefined>(undefined);
	let status = $state('');

	const refusal = $derived<FormRefusal | undefined>(
		chosen === 'refused' ? { field: 'amount', text: 'Requests above EUR 25.00 need a receipt. Attach it, then send again.' } : undefined
	);

	function onSubmit(): void {
		status = 'Request sent. The values are still in the form for this demo.';
		form?.markSaved();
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
	<Button size="sm" variant="outline" onclick={() => form?.guard(() => (status = 'Left the page.'))}>Leave the page</Button>
</div>

<div class="mt-3">
	<FormPage
		bind:this={form}
		{contract}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
		{labels}
		bind:values
		{refusal}
		state={chosen}
		{commands}
		options={{ owner: owners }}
		{onSubmit}
	/>
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
