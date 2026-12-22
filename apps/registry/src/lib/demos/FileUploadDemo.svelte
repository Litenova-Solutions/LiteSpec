<script lang="ts">
	import FileUpload, {
		type FileUploadHooks,
		type FileUploadLabels,
		type UploadedFile,
		type UploadRules
	} from '#blocks/FileUpload.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const labels = $derived<FileUploadLabels>(
		locale === 'nl'
			? {
				choose: 'Bestand kiezen',
				replace: 'Bestand vervangen',
				remove: 'Bestand verwijderen',
				cancel: 'Upload annuleren',
				open: 'Document openen',
				undo: 'Ongedaan maken',
				drop: 'of sleep een bestand hierheen',
				dropActive: 'Laat los om dit bestand te uploaden',
				noFile: 'Geen bestand gekozen',
				units: { B: 'B', KB: 'KB', MB: 'MB', GB: 'GB' },
				uploading: (percent) => `Uploaden, ${percent} procent`,
				done: 'Upload voltooid',
				uploadFailed: 'Het bestand kon niet worden geupload. Probeer het opnieuw.',
				wrongType: (accepted) => `Het bestand moet een van deze typen zijn: ${accepted}.`,
				tooLarge: (maxSize) => `Het bestand moet kleiner zijn dan ${maxSize}.`,
				tooSmall: (minSize) => `Het bestand moet groter zijn dan ${minSize}.`,
				empty: 'Het bestand is leeg.',
				removed: (name) => `${name} verwijderd.`
			}
			: {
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
			}
	);

	const documentRules: UploadRules = {
		accept: ['application/pdf', 'image/*', '.pdf'],
		maxBytes: 5 * 1024 * 1024
	};
	const receiptRules: UploadRules = { accept: ['application/pdf'], maxBytes: 5 * 1024 * 1024, minBytes: 1024 };

	// A fake upload: it reports progress in eighths every 250 ms. It succeeds, fails halfway, or holds at half until the signal aborts it.
	function fakeUpload(mode: 'succeed' | 'fail' | 'hold') {
		return (file: File, hooks: FileUploadHooks) =>
			new Promise<UploadedFile>((resolve, reject) => {
				let fraction = 0;
				const timer = setInterval(() => {
					fraction = Math.min(1, fraction + 0.125);
					hooks.onProgress(fraction);
					if (mode === 'fail' && fraction >= 0.5) {
						finish();
						reject(new Error('The upload stopped.'));
					} else if (mode === 'hold' && fraction >= 0.5) {
						clearInterval(timer);
					} else if (mode === 'succeed' && fraction >= 1) {
						finish();
						resolve({ name: file.name, size: file.size, type: file.type, id: `stored-${file.name}` });
					}
				}, 250);
				const onAbort = () => {
					finish();
					reject(new DOMException('The upload was cancelled.', 'AbortError'));
				};
				function finish(): void {
					clearInterval(timer);
					hooks.signal.removeEventListener('abort', onAbort);
				}
				hooks.signal.addEventListener('abort', onAbort);
			});
	}

	let supporting = $state<UploadedFile | null>(null);
	let receipt = $state<UploadedFile | null>({
		name: 'receipt-march.pdf',
		size: 245760,
		type: 'application/pdf',
		id: 'stored-receipt-march'
	});
	let failing = $state<UploadedFile | null>(null);
	let holding = $state<UploadedFile | null>(null);
	let refused = $state<UploadedFile | null>(null);
	let disabledValue = $state<UploadedFile | null>({ name: 'signed-form.pdf', size: 51200, type: 'application/pdf' });
	let longValue = $state<UploadedFile | null>({
		name: 'site-inspection-report-north-quay-building-c-level-3-final-revision-with-annex-and-photographs.pdf',
		size: 2576980377,
		type: 'application/pdf'
	});

	let opened = $state('');
</script>

<div class="max-w-md space-y-6">
	<FileUpload
		bind:value={supporting}
		rules={documentRules}
		upload={fakeUpload('succeed')}
		label={stress ? 'Supporting document for the expense claim, with the receipts and the approval email' : 'Supporting document'}
		description="A PDF or an image, up to 5 MB."
		{labels}
		onOpen={(file) => (opened = file.name)}
	/>

	<FileUpload
		bind:value={receipt}
		rules={receiptRules}
		upload={fakeUpload('succeed')}
		label="Receipt on file"
		description="A PDF of at least 1 KB."
		{labels}
		onOpen={(file) => (opened = file.name)}
	/>

	<FileUpload
		bind:value={failing}
		rules={documentRules}
		upload={fakeUpload('fail')}
		label="Upload that fails"
		{labels}
	/>

	<FileUpload
		bind:value={holding}
		rules={documentRules}
		upload={fakeUpload('hold')}
		label="Upload that holds until cancelled"
		{labels}
	/>

	<FileUpload
		bind:value={refused}
		rules={documentRules}
		upload={fakeUpload('succeed')}
		label="Checked by the document service"
		error="The document service refused this file. Send a copy without the protection."
		{labels}
	/>

	<FileUpload
		bind:value={disabledValue}
		rules={documentRules}
		upload={fakeUpload('succeed')}
		label="Disabled"
		disabled
		{labels}
	/>

	<FileUpload
		bind:value={longValue}
		rules={documentRules}
		upload={fakeUpload('succeed')}
		label="Long file name and a large size"
		{labels}
		onOpen={(file) => (opened = file.name)}
	/>

	<p class="text-sm text-muted-foreground" aria-live="polite">
		Opened: <span class="font-medium text-foreground break-all">{opened || '(none)'}</span>
	</p>
</div>
