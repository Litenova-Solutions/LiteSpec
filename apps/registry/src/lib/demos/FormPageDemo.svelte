<script lang="ts">
	import FormPage, { type FormContract, type FormPageLabels } from '#blocks/FormPage.svelte';
	import type { DateTimeFieldConfig, FormFieldLineItems, FormFieldUpload } from '#blocks/FormFields.svelte';
	import type { DateTimeInputLabels } from '#blocks/DateTimeInput.svelte';
	import type { FileUploadHooks, FileUploadLabels } from '#blocks/FileUpload.svelte';
	import type { UploadedFile } from '#blocks/file-upload-helpers.js';
	import type { LineItemsEditorLabels } from '#blocks/LineItemsEditor.svelte';
	import type { FormRefusal } from '#blocks/template-helpers.js';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// The request the route names. The route fills it, so the form draws no control for it.
	const requestField: FormField = {
		name: 'request',
		kind: 'id',
		required: true,
		identifies: 'aggregate/demo.request',
		fromRoute: 'requestId'
	};

	// One field of every control kind the registry draws, in record order.
	const fields: FormField[] = [
		requestField,
		{ name: 'title', kind: 'text', required: true },
		{ name: 'email', kind: 'email', required: true },
		{ name: 'amount', kind: 'decimal', required: true },
		{ name: 'price', kind: 'money', required: false },
		{ name: 'agreed', kind: 'boolean', required: true },
		{ name: 'dueDate', kind: 'date', required: false },
		{ name: 'sentAt', kind: 'date-time', required: false },
		{ name: 'remindAt', kind: 'date-time', required: false },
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
		{
			name: 'lines',
			kind: 'list',
			required: false,
			item: {
				name: 'line',
				kind: 'object',
				required: false,
				fields: [
					{ name: 'description', kind: 'text', required: true },
					{ name: 'quantity', kind: 'integer', required: true },
					{ name: 'amount', kind: 'money', required: true }
				]
			}
		},
		{ name: 'file', kind: 'file', required: false, contentTypes: ['application/pdf'], maxSize: 5_000_000 }
	];

	const fileLabels: FileUploadLabels = {
		choose: 'Choose file',
		replace: 'Replace file',
		remove: 'Remove file',
		cancel: 'Cancel upload',
		open: 'Open document',
		undo: 'Undo',
		drop: 'or drop a file here',
		dropActive: 'Release to upload this file',
		noFile: 'No file chosen',
		units: { B: 'bytes', KB: 'KB', MB: 'MB', GB: 'GB' },
		uploading: (percent) => `Uploading, ${percent} percent`,
		done: 'Upload complete',
		uploadFailed: 'The file could not be uploaded. Try again.',
		wrongType: (accepted) => `The selected file must be one of: ${accepted}.`,
		tooLarge: (maxSize) => `The selected file must be smaller than ${maxSize}.`,
		tooSmall: (minSize) => `The selected file must be larger than ${minSize}.`,
		empty: 'The selected file is empty.',
		removed: (name) => `${name} removed.`
	};

	// The upload resolves after about one second, with progress in quarters.
	function resolvingUpload(file: File, hooks: FileUploadHooks): Promise<UploadedFile> {
		return new Promise<UploadedFile>((resolve) => {
			let fraction = 0;
			const timer = setInterval(() => {
				fraction = Math.min(1, fraction + 0.25);
				hooks.onProgress(fraction);
				if (fraction < 1) return;
				clearInterval(timer);
				resolve({ name: file.name, size: file.size, type: file.type, id: `stored-${file.name}` });
			}, 250);
			hooks.signal.addEventListener('abort', () => clearInterval(timer));
		});
	}

	const uploads: Record<string, FormFieldUpload> = {
		file: { upload: resolvingUpload, labels: fileLabels, locale: 'en' }
	};

	const lineLabels: Omit<LineItemsEditorLabels, 'columns'> = {
		caption: 'Lines',
		cellName: (header, line) => `${header}, line ${line}`,
		add: 'Add line',
		remove: (line) => `Remove line ${line}`,
		moveUp: (line) => `Move line ${line} up`,
		moveDown: (line) => `Move line ${line} down`,
		total: 'Total',
		debit: 'Debit',
		credit: 'Credit',
		difference: 'Difference',
		balanced: 'Balanced',
		outOfBalance: (amount) => `Out of balance by ${amount}`,
		skipped: (count) => `${count} amounts are not counted`,
		errors: {
			required: 'Enter a value',
			'invalid-amount': 'Enter an amount, such as 12.50',
			'too-many-decimals': 'This currency has fewer decimals',
			negative: 'Enter a positive amount',
			'invalid-quantity': 'Enter a whole number above zero'
		},
		removed: (line) => `Line ${line} removed`,
		undo: 'Undo',
		empty: 'No lines yet.',
		maxReached: (max) => `At most ${max} lines`,
		choose: 'Choose',
		none: 'No amount'
	};

	const lineItems: Record<string, FormFieldLineItems> = {
		lines: { currency: 'EUR', totalColumn: 'amount', labels: lineLabels, locale: 'en-GB' }
	};

	// The reminder time, as in the form fields demo: Europe/Amsterdam or America/New_York.
	const reminderLabels: DateTimeInputLabels = {
		date: 'Date',
		time: 'Time',
		zone: 'Time zone',
		calendar: 'Open calendar',
		clear: 'Clear date',
		dateInvalid: 'Enter a date as YYYY-MM-DD',
		incomplete: 'Enter both a date and a time',
		resolved: 'Resolves to',
		gap: 'This wall time does not exist in the chosen zone. Choose another time.',
		overlap: 'This wall time happens twice in the chosen zone. Choose which one applies.',
		earlier: 'First time',
		later: 'Second time',
		timeWords: {
			invalid: 'Enter a time such as 09:30',
			increase: 'Later by 15 minutes',
			decrease: 'Earlier by 15 minutes',
			am: 'a.m.',
			pm: 'p.m.'
		}
	};

	const dateTimes: Record<string, DateTimeFieldConfig> = {
		remindAt: {
			zones: [
				{ id: 'Europe/Amsterdam', label: 'Amsterdam' },
				{ id: 'America/New_York', label: 'New York' }
			],
			zone: 'Europe/Amsterdam',
			hourCycle: 24,
			labels: reminderLabels
		}
	};

	const contract: FormContract = {
		form: { command: 'demo.submit-form', fields },
		states: ['ready', 'submitting', 'refused', 'error', 'forbidden']
	};

	// The same command with its route-bound field alone: a form with nothing for the reader to set.
	const routeOnlyContract: FormContract = {
		form: { command: 'demo.submit-form', fields: [requestField] },
		states: contract.states
	};
	let onlyRouteBound = $state(false);
	const shownContract = $derived(onlyRouteBound ? routeOnlyContract : contract);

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
			request: { label: 'Request' },
			title: { label: longLabel, hint: 'A short name for the request.' },
			email: { label: 'Work email', placeholder: 'name@example.com' },
			amount: { label: 'Amount', hint: 'Decimal text, without a currency sign.' },
			price: { label: 'Price', hint: 'The amount and its three-letter currency code.' },
			agreed: { label: 'I confirm the details are correct' },
			dueDate: { label: 'Due date' },
			sentAt: { label: 'Sent at' },
			remindAt: { label: 'Reminder', hint: 'Sent at this wall time in the chosen zone.' },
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
			lines: { label: 'Expense lines' },
			'lines.description': { label: 'Description' },
			'lines.quantity': { label: 'Quantity' },
			'lines.amount': { label: 'Amount' },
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
		request: '',
		title: '',
		email: '',
		amount: '',
		price: null,
		agreed: false,
		dueDate: '',
		sentAt: '',
		remindAt: '',
		duration: '',
		priority: '',
		region: '',
		category: '',
		channels: [],
		tags: [],
		owner: '',
		'address.city': '',
		'address.zip': '',
		lines: [],
		file: null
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
	<Button
		size="sm"
		variant={onlyRouteBound ? 'default' : 'outline'}
		aria-pressed={onlyRouteBound}
		onclick={() => (onlyRouteBound = !onlyRouteBound)}>Only the route-bound field</Button
	>
</div>

<div class="mt-3">
	<FormPage
		bind:this={form}
		contract={shownContract}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'a-time-with-the-zone-on-every-value' }}
		{labels}
		bind:values
		{refusal}
		state={chosen}
		{commands}
		options={{ owner: owners }}
		{uploads}
		{lineItems}
		{dateTimes}
		{onSubmit}
	/>
</div>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
