<script lang="ts" module>
	import type { FileRefusalCode, SizeUnit, UploadedFile, UploadRules } from './file-upload-helpers.js';

	export type { UploadedFile, UploadRules };

	// What the consumer's upload function receives besides the file: the progress it reports as a fraction, and the signal a cancel aborts.
	export interface FileUploadHooks {
		onProgress(fraction: number): void;
		signal: AbortSignal;
	}

	// Every visible word of the item. The consumer supplies them in its locale.
	export interface FileUploadLabels {
		choose: string;
		replace: string;
		remove: string;
		cancel: string;
		open: string;
		undo: string;
		drop: string;
		dropActive: string;
		noFile: string;
		units: Record<SizeUnit, string>;
		uploading: (percent: number) => string;
		done: string;
		uploadFailed: string;
		wrongType: (accepted: string) => string;
		tooLarge: (maxSize: string) => string;
		tooSmall: (minSize: string) => string;
		empty: string;
		removed: (name: string) => string;
	}

	export type { FileRefusalCode };
</script>

<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import {
		Field,
		FieldDescription,
		FieldError,
		FieldLabel
	} from '#lib/components/ui/field/index.js';
	import { Progress } from '#lib/components/ui/progress/index.js';
	import { cn } from '#lib/utils.js';
	import {
		acceptAttribute,
		announcedQuarter,
		nextRemovalNotice,
		nextUploadStatus,
		sizeText,
		undoValue,
		validateFile,
		type RemovalNotice,
		type UploadEvent,
		type UploadStatus
	} from './file-upload-helpers.js';

	let {
		value = $bindable(null),
		rules,
		upload,
		label,
		description,
		error,
		required = false,
		disabled = false,
		locale,
		labels,
		onOpen,
		class: className = ''
	}: {
		// The file the record holds, or null for none.
		value?: UploadedFile | null;
		rules: UploadRules;
		// The consumer's upload. The item sends no request itself. It resolves with the stored file and rejects on failure.
		upload: (file: File, hooks: FileUploadHooks) => Promise<UploadedFile>;
		label: string;
		description?: string | undefined;
		// A refusal from the server, drawn as the field error when no local check fails.
		error?: string | undefined;
		required?: boolean | undefined;
		disabled?: boolean | undefined;
		// Locale of the size numbers.
		locale?: string | undefined;
		labels: FileUploadLabels;
		// Draws an Open button for the held file when given.
		onOpen?: ((file: UploadedFile) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const inputId = $props.id();
	const descriptionId = `${inputId}-description`;
	const errorId = `${inputId}-error`;

	let fileInput = $state<HTMLInputElement | null>(null);
	let status = $state<UploadStatus>({ kind: 'idle' });
	// The file being uploaded. Null once the upload ends.
	let pending = $state<UploadedFile | null>(null);
	let refusal = $state<FileRefusalCode | null>(null);
	let dragging = $state(false);
	let notice = $state<RemovalNotice>({ kind: 'none' });
	// Text of the polite live region for progress quarters, the end of an upload and a refusal.
	let announcement = $state('');
	let lastAnnounced = 0;
	let activeController: AbortController | null = null;
	// Each upload and each removal takes a number; a result for an earlier number is ignored.
	let runId = 0;

	const uploading = $derived(status.kind === 'uploading');
	const percent = $derived(status.kind === 'uploading' ? Math.round(status.progress * 100) : 0);
	const shown = $derived(pending ?? value);
	const refusalText = $derived(refusal === null ? undefined : refusalMessage(refusal));
	const uploadError = $derived(status.kind === 'failed' ? labels.uploadFailed : undefined);
	const shownError = $derived(refusalText ?? uploadError ?? error);
	const describedBy = $derived(
		[description !== undefined ? descriptionId : undefined, shownError !== undefined ? errorId : undefined]
			.filter((part) => part !== undefined)
			.join(' ') || undefined
	);

	function sizeLabel(bytes: number): string {
		const { value: amount, unit } = sizeText(bytes);
		return `${new Intl.NumberFormat(locale, { maximumFractionDigits: 1 }).format(amount)} ${labels.units[unit]}`;
	}

	function refusalMessage(code: FileRefusalCode): string {
		if (code === 'wrong-type') return labels.wrongType(rules.accept.join(', '));
		if (code === 'too-large') return labels.tooLarge(sizeLabel(rules.maxBytes));
		if (code === 'too-small') return labels.tooSmall(sizeLabel(rules.minBytes ?? 0));
		return labels.empty;
	}

	function dispatch(event: UploadEvent): void {
		status = nextUploadStatus(status, event);
	}

	function chooseFile(file: File): void {
		notice = nextRemovalNotice(notice, { type: 'dismiss' });
		const check = validateFile(file, rules);
		if (!check.ok) {
			refusal = check.code;
			announcement = refusalMessage(check.code);
			return;
		}
		refusal = null;
		const current = ++runId;
		const controller = new AbortController();
		activeController = controller;
		pending = { name: file.name, size: file.size, type: file.type };
		lastAnnounced = 0;
		announcement = '';
		dispatch({ type: 'start' });
		upload(file, {
			signal: controller.signal,
			onProgress(fraction) {
				if (current !== runId) return;
				dispatch({ type: 'progress', fraction });
				const quarter = announcedQuarter(lastAnnounced, fraction);
				if (quarter !== undefined) {
					lastAnnounced = quarter;
					announcement = labels.uploading(quarter * 25);
				}
			}
		}).then(
			(stored) => {
				if (current !== runId) return;
				activeController = null;
				pending = null;
				value = stored;
				dispatch({ type: 'succeed' });
				announcement = labels.done;
			},
			() => {
				if (current !== runId) return;
				activeController = null;
				pending = null;
				dispatch({ type: 'fail' });
				announcement = labels.uploadFailed;
			}
		);
	}

	function cancelUpload(): void {
		runId++;
		activeController?.abort();
		activeController = null;
		pending = null;
		announcement = '';
		dispatch({ type: 'cancel' });
	}

	function removeFile(): void {
		runId++;
		notice = nextRemovalNotice(notice, { type: 'remove', file: value });
		value = null;
		refusal = null;
		dispatch({ type: 'remove' });
	}

	function openFile(): void {
		if (value !== null) onOpen?.(value);
	}

	function undoRemove(): void {
		const restored = undoValue(notice);
		notice = nextRemovalNotice(notice, { type: 'undo' });
		if (restored !== null) value = restored;
	}

	function handleInput(event: Event & { currentTarget: HTMLInputElement }): void {
		const file = event.currentTarget.files?.[0];
		// Clearing the input lets the same file be chosen again after a refusal.
		event.currentTarget.value = '';
		if (file !== undefined) chooseFile(file);
	}

	function handleDragOver(event: DragEvent): void {
		if (disabled || uploading) return;
		event.preventDefault();
		dragging = true;
	}

	function handleDrop(event: DragEvent): void {
		event.preventDefault();
		dragging = false;
		if (disabled || uploading) return;
		const file = event.dataTransfer?.files[0];
		if (file !== undefined) chooseFile(file);
	}
</script>

<Field data-invalid={shownError !== undefined} class={cn('min-w-0', className)}>
	<FieldLabel for={inputId}>{label}</FieldLabel>
	{#if description !== undefined}
		<FieldDescription id={descriptionId}>{description}</FieldDescription>
	{/if}
	<!-- The picker opens from the Choose or Replace button, or from the label. The input itself takes no tab stop. -->
	<input
		bind:this={fileInput}
		id={inputId}
		type="file"
		class="hidden"
		tabindex={-1}
		accept={acceptAttribute(rules.accept)}
		{required}
		{disabled}
		aria-invalid={shownError !== undefined}
		aria-describedby={describedBy}
		onchange={handleInput}
	/>
	<div class="grid min-w-0 gap-2" ondragover={handleDragOver} ondragleave={() => (dragging = false)} ondrop={handleDrop} role="presentation">
		{#if shown !== null}
			<div class="flex min-w-0 flex-wrap items-center gap-2 rounded-md border border-input p-3">
				<div class="min-w-0 flex-[1_1_12rem]">
					<p class="font-medium break-all">{shown.name}</p>
					<p class="text-sm text-muted-foreground">
						{sizeLabel(shown.size)}{#if uploading}, {labels.uploading(percent)}{:else if status.kind === 'done'}, {labels.done}{/if}
					</p>
				</div>
				{#if uploading}
					<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" onclick={cancelUpload}>{labels.cancel}</Button>
				{:else if value !== null}
					{#if onOpen !== undefined}
						<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={() => openFile()}>{labels.open}</Button>
					{/if}
					<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={() => fileInput?.click()}>{labels.replace}</Button>
					<Button variant="ghost" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={removeFile}>{labels.remove}</Button>
				{/if}
			</div>
		{:else}
			<div
				data-dragging={dragging}
				class={cn(
					'flex min-w-0 flex-wrap items-center justify-between gap-3 rounded-md border p-4',
					dragging ? 'border-solid border-ring' : 'border-dashed border-input'
				)}
			>
				<p class="min-w-0 text-sm text-muted-foreground">{dragging ? labels.dropActive : labels.drop}</p>
				<Button
					variant="outline"
					class="min-h-11 md:min-h-8"
					disabled={disabled}
					aria-describedby={describedBy}
					onclick={() => fileInput?.click()}
				>
					{labels.choose}
				</Button>
			</div>
		{/if}
		{#if uploading}
			<Progress value={percent} max={100} aria-label={labels.uploading(percent)} />
		{/if}
	</div>
	{#if shownError !== undefined}
		<FieldError id={errorId}>{shownError}</FieldError>
	{/if}
	<p class="sr-only" aria-live="polite">{announcement}</p>
	<div class="text-sm" aria-live="polite">
		{#if notice.kind === 'removed'}
			<p class="flex flex-wrap items-center gap-2">
				<span class="min-w-0 break-all">{labels.removed(notice.file.name)}</span>
				<Button variant="link" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={undoRemove}>{labels.undo}</Button>
			</p>
		{/if}
	</div>
</Field>
