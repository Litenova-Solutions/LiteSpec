<script lang="ts">
	import FormFields, {
		type DateTimeFieldConfig,
		type FormFieldLineItems,
		type FormFieldMarks,
		type FormFieldUpload,
		type FormFieldsLabels
	} from '#blocks/FormFields.svelte';
	import type { DateTimeInputLabels } from '#blocks/DateTimeInput.svelte';
	import type { FileUploadHooks, FileUploadLabels } from '#blocks/FileUpload.svelte';
	import type { UploadedFile } from '#blocks/file-upload-helpers.js';
	import type { LineItemsEditorLabels } from '#blocks/LineItemsEditor.svelte';
	import type { FormField, FormValues } from '#blocks/template-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	// One field of every control kind the registry draws, in record order. The route-bound request is never drawn.
	const fields: (FormField & FormFieldMarks)[] = [
		{ name: 'request', kind: 'id', required: true, identifies: 'aggregate/demo.request', fromRoute: 'requestId' },
		{ name: 'title', kind: 'text', required: true },
		{ name: 'email', kind: 'email', required: true, autocomplete: 'email' },
		{ name: 'amount', kind: 'decimal', required: true },
		{ name: 'passphrase', kind: 'text', required: false, secret: true, autocomplete: 'new-password' },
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
		{ name: 'receipt', kind: 'id', required: false, identifies: 'aggregate/spending.receipt' },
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
		{ name: 'file', kind: 'file', required: false, contentTypes: ['application/pdf'], maxSize: 5_000_000 },
		{ name: 'scan', kind: 'file', required: false, contentTypes: ['image/png'], maxSize: 1_000_000 }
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
		remindAt: { label: 'Reminder', hint: 'Sent at this wall time in the chosen zone.' },
		duration: { label: 'Duration', hint: 'Such as PT2H for two hours.' },
		priority: { label: 'Priority', choices: { low: 'Low', normal: 'Normal', high: 'High' } },
		region: { label: 'Region', placeholder: 'Choose a region' },
		category: { label: 'Category' },
		channels: { label: 'Channels', choices: { email: 'Email', phone: 'Phone', post: 'Post', chat: 'Chat' } },
		tags: { label: 'Tags' },
		owner: { label: 'Owner', hint: 'The employee who answers for the request.' },
		receipt: { label: 'Receipt', hint: 'The identifier of an attached receipt; no receipts are listed, so type it.' },
		address: { label: 'Address' },
		'address.city': { label: 'City' },
		'address.zip': { label: 'Postcode' },
		lines: { label: 'Expense lines', hint: 'Each line is one cost, in euro.' },
		'lines.description': { label: 'Description' },
		'lines.quantity': { label: 'Quantity' },
		'lines.amount': { label: 'Amount' },
		file: { label: 'Supporting file', hint: 'A PDF up to 5 MB.' },
		scan: { label: 'Scanned receipt', hint: 'A PNG up to 1 MB.' }
	});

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

	// The upload resolves after a delay of about one second, or rejects at its end, with progress in quarters.
	function upload(outcome: 'resolve' | 'reject') {
		return (file: File, hooks: FileUploadHooks) =>
			new Promise<UploadedFile>((resolve, reject) => {
				let fraction = 0;
				const timer = setInterval(() => {
					fraction = Math.min(1, fraction + 0.25);
					hooks.onProgress(fraction);
					if (fraction < 1) return;
					clearInterval(timer);
					if (outcome === 'resolve') resolve({ name: file.name, size: file.size, type: file.type, id: `stored-${file.name}` });
					else reject(new Error('The upload stopped.'));
				}, 250);
				hooks.signal.addEventListener('abort', () => {
					clearInterval(timer);
					reject(new Error('The upload was cancelled.'));
				});
			});
	}

	const uploads: Record<string, FormFieldUpload> = {
		file: { upload: upload('resolve'), labels: fileLabels, locale: 'en' },
		scan: { upload: upload('reject'), labels: fileLabels, locale: 'en' }
	};

	const lineLabels: Omit<LineItemsEditorLabels, 'columns'> = {
		caption: 'Expense lines',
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

	// The reminder time is read in Europe/Amsterdam or America/New_York. Type 2026-03-29 at 02:30 for a gap in Amsterdam,
	// and 2026-10-25 at 02:30 for a wall time that happens twice.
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

	let values = $state<FormValues>({
		request: '',
		title: '',
		email: '',
		amount: '',
		passphrase: '',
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
		receipt: '',
		'address.city': '',
		'address.zip': '',
		lines: [],
		file: null,
		scan: null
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
		{uploads}
		{lineItems}
		{dateTimes}
		revealLabels={{ show: 'Show passphrase', hide: 'Hide passphrase' }}
		entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'a-time-with-the-zone-on-every-value' }}
	/>
</div>
