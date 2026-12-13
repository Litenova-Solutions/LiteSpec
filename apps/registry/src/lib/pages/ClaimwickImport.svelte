<script lang="ts">
	import WizardPage, { type WizardContract, type WizardPageLabels, type WizardPageStep, type WizardRefusal } from '#blocks/WizardPage.svelte';
	import ImportMapper, { type ImportMapperLabels, type ImportMapping } from '#blocks/ImportMapper.svelte';
	import type { FileUploadLabels } from '#blocks/FileUpload.svelte';
	import type { FormValues, TemplateCommand } from '#blocks/template-helpers.js';
	import {
		parseCsv,
		suggestMapping,
		unmappedRequiredOf,
		validateRows,
		type ImportCheckOptions
	} from '#blocks/import-helpers.js';
	import { untrack } from 'svelte';
	import type { GalleryState } from './gallery.js';
	import { SEED_IMPORT_CSV, SEED_IMPORT_TARGETS } from './seed.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The state the page starts in. The address sets it once, when the page is drawn.
	const preset = untrack(() => stateProp);

	// The file the import takes: one CSV file, up to 1 MB. The upload checks both before it reads the file.
	const contract: WizardContract = {
		form: {
			command: 'use-case/spending.import-expenses',
			fields: [{ name: 'file', kind: 'file', required: true, contentTypes: ['text/csv', 'application/vnd.ms-excel'], maxSize: 1048576 }]
		},
		states: ['refused', 'error']
	};

	// Three steps. The last step is the review, and the final command of that step imports the rows.
	const steps: WizardPageStep[] = [
		{ id: 'upload', label: 'Upload the file', fields: ['file'] },
		{ id: 'map', label: 'Map the columns', fields: [] },
		{ id: 'review', label: 'Review and import', fields: [] }
	];

	const rowsText = (count: number): string => (count === 1 ? '1 row' : `${count} rows`);

	const importOptions: ImportCheckOptions = { currency: 'EUR', dateFormat: 'dmy' };

	// The preset file of the refused state: the seeded file the review draws its errors from.
	const presetFile = preset === 'refused' ? { name: 'expenses-march.csv', size: SEED_IMPORT_CSV.length, type: 'text/csv' } : undefined;

	let values = $state<FormValues>(presetFile === undefined ? {} : { file: presetFile });
	let csv = $state(preset === 'refused' ? SEED_IMPORT_CSV : '');
	let mapping = $state<ImportMapping>(untrack(() => suggestMapping(parseCsv(csv).headers, SEED_IMPORT_TARGETS)));
	let stepId = $state<string | undefined>(preset === 'refused' ? 'review' : undefined);

	const parsed = $derived(parseCsv(csv));
	const rowErrors = $derived(validateRows(parsed.rows, mapping, SEED_IMPORT_TARGETS, importOptions));
	const unmapped = $derived(unmappedRequiredOf(SEED_IMPORT_TARGETS, mapping));

	const mapperLabels: ImportMapperLabels = {
		mappingCaption: 'Columns of the file',
		fieldLabel: { description: 'Description', amount: 'Amount', spentOn: 'Spent on', category: 'Category', receipt: 'Receipt' },
		required: 'Required',
		choose: 'Choose a column',
		leaveUnmapped: 'Leave unmapped',
		sample: 'Sample',
		noValue: 'No value',
		counts: {
			rows: (count) => `${rowsText(count)} in the file`,
			valid: (count) => `${rowsText(count)} ready to import`,
			withErrors: (count) => `${rowsText(count)} with errors`
		},
		blocked: (names) => `Map the required columns before you import: ${names.join(', ')}.`,
		errorsTitle: 'Rows with errors',
		errorLine: (row, field, reason) => `Row ${row}, ${field}: ${reason}`,
		moreErrors: (count) => `${count} more errors are not listed here.`,
		reasons: {
			required: 'Enter a value',
			'invalid-integer': 'Enter a whole number',
			'invalid-decimal': 'Enter an amount such as 48.90',
			'invalid-date': 'Enter a date that exists, such as 03-11-2026',
			'not-a-choice': 'Choose one of the categories',
			'too-many-decimals': 'Use at most two decimal places'
		},
		preview: 'Rows as they will be imported',
		rowColumn: 'Row',
		previewCount: (shown, total) => `Showing ${shown} of ${total} rows`,
		invalid: 'Error',
		empty: { title: 'The file has no rows', description: 'Choose a file with a header line and at least one row.' },
		loading: 'Reading the file',
		error: { title: 'The file could not be read', description: 'Choose the file again.' }
	};

	const uploadLabels: FileUploadLabels = {
		choose: 'Choose a CSV file',
		replace: 'Replace the file',
		remove: 'Remove the file',
		cancel: 'Cancel',
		open: 'Open the file',
		undo: 'Undo',
		drop: 'Drop a CSV file here',
		dropActive: 'Drop the file to upload it',
		noFile: 'No file chosen',
		units: { B: 'B', KB: 'KB', MB: 'MB', GB: 'GB' },
		uploading: (percent) => `Uploading, ${percent} percent`,
		done: 'Uploaded',
		uploadFailed: 'The file could not be read',
		wrongType: (accepted) => `Choose a file of type ${accepted}`,
		tooLarge: (maxSize) => `The file is larger than ${maxSize}`,
		tooSmall: (minSize) => `The file is smaller than ${minSize}`,
		empty: 'The file is empty',
		removed: (name) => `${name} was removed`
	};

	// The upload reads the file and holds its rows. A file whose quoted field never closes is refused by the upload.
	async function uploadFile(file: File) {
		const text = await file.text();
		parseCsv(text);
		csv = text;
		mapping = suggestMapping(parseCsv(text).headers, SEED_IMPORT_TARGETS);
		refusal = undefined;
		return { name: file.name, size: file.size, type: file.type };
	}

	const uploads = { file: { upload: uploadFile, labels: uploadLabels } };

	// Why the import cannot start yet, or undefined when every column is mapped and every row is valid.
	function blockedText(): string | undefined {
		if (unmapped.length > 0) {
			const names = unmapped.map((name) => mapperLabels.fieldLabel[name] ?? name);
			return `Map the required columns before you import: ${names.join(', ')}.`;
		}
		if (rowErrors.length > 0) return `Fix the ${rowsText(rowErrors.length)} with errors before you import.`;
		return undefined;
	}

	// The refusal sits in the summary of the review. A gallery state that draws it starts with it.
	let refusal = $state<WizardRefusal | undefined>(preset === 'refused' ? { text: blockedText() ?? '' } : undefined);

	// The import runs only when the review lists no row error and every required column is mapped.
	function onSubmit(): void {
		const text = blockedText();
		refusal = text === undefined ? undefined : { text };
	}

	const labels: WizardPageLabels = {
		title: 'Import expenses',
		description: 'Import expenses from a CSV file. Nothing is saved until you import.',
		back: 'Back to expenses',
		previous: 'Back',
		next: 'Continue',
		progress: 'Import progress',
		fields: {
			file: { label: 'CSV file', hint: 'One .csv file, up to 1 MB.' }
		},
		review: {
			heading: 'Check the import',
			yes: 'Yes',
			no: 'No',
			change: (label) => `Change ${label.toLowerCase()}`
		},
		submit: 'Import expenses',
		submitting: 'Importing expenses',
		required: (label) => `${label} is required`,
		invalid: (label) => `${label} is not in the right form`,
		errorSummaryTitle: 'This import cannot start yet',
		leave: {
			title: 'Leave without importing?',
			description: 'The rows of this file are not imported yet, and the choices on this page are lost when you leave.',
			stay: 'Stay on the page',
			leave: 'Leave the page'
		},
		states: {
			submitting: { title: 'Importing the expenses' },
			error: {
				title: 'The import could not start',
				description: 'Your file is still here. Choose the file again.'
			}
		}
	};

	const entryFormats = { money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' } as const;

	const commands: TemplateCommand[] = [{ id: 'use-case/spending.list-expenses', label: 'Cancel', href: '#expenses' }];
</script>

{#snippet stepContent(id: string)}
	{#if id === 'map'}
		<ImportMapper
			headers={parsed.headers}
			rows={parsed.rows}
			targets={SEED_IMPORT_TARGETS}
			bind:mapping
			stage="map"
			labels={mapperLabels}
			currency="EUR"
			dateFormat="dmy"
			maxPreviewRows={6}
			maxErrorsShown={5}
		/>
	{/if}
{/snippet}

{#snippet review()}
	<h2 class="text-section-title break-words">{labels.review.heading}</h2>
	<ImportMapper
		headers={parsed.headers}
		rows={parsed.rows}
		targets={SEED_IMPORT_TARGETS}
		bind:mapping
		stage="review"
		labels={mapperLabels}
		currency="EUR"
		dateFormat="dmy"
		maxPreviewRows={6}
		maxErrorsShown={5}
	/>
{/snippet}

<WizardPage
	{contract}
	{entryFormats}
	{labels}
	{steps}
	bind:values
	bind:stepId
	{refusal}
	state={stateProp === 'error' || stateProp === 'refused' ? stateProp : 'ready'}
	{commands}
	{uploads}
	backHref="#expenses"
	{stepContent}
	{review}
	{onSubmit}
/>
