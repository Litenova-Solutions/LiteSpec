<script lang="ts">
	import FormFields, { type FormFieldMarks, type FormFieldsLabels } from '#blocks/FormFields.svelte';
	import type { FormField, FormValues } from '#blocks/template-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// One field of every control kind the registry draws, in record order.
	const fields: (FormField & FormFieldMarks)[] = [
		{ name: 'title', kind: 'text', required: true },
		{ name: 'email', kind: 'email', required: true, autocomplete: 'email' },
		{ name: 'amount', kind: 'decimal', required: true },
		{ name: 'passphrase', kind: 'text', required: false, secret: true, autocomplete: 'new-password' },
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

	const owners = [
		{ value: 'EMP-101', label: 'Ava Brandt' },
		{ value: 'EMP-102', label: 'Jonas Reyes' },
		{ value: 'EMP-103', label: 'Mina Okafor' }
	];

	const labels = $derived<FormFieldsLabels>({
		title: {
			label: stress
				? 'Description of the business purpose, with the names of every attendee and the project it supports'
				: 'Business purpose',
			hint: 'A short name for the request.'
		},
		email: { label: 'Work email', placeholder: 'name@example.com' },
		passphrase: { label: 'Passphrase', hint: 'Hidden until you press the reveal toggle.' },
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
	});

	let values = $state<FormValues>({
		title: '',
		email: '',
		amount: '',
		passphrase: '',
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

	// Two messages, so the error line and the described-by link draw on two controls.
	const errors: Record<string, string> = {
		email: 'Work email is not valid',
		agreed: 'Tick to confirm the details'
	};
</script>

<div class="max-w-form-body">
	<FormFields
		{fields}
		bind:values
		{errors}
		{labels}
		options={{ owner: owners }}
		revealLabels={{ show: 'Show passphrase', hide: 'Hide passphrase' }}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals' }}
	/>
</div>
