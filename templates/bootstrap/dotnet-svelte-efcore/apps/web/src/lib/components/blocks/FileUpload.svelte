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

	// One file in the multi-file queue. The caller owns the list and the upload of each file; the item only presents it.
	export interface FileUploadQueueItem {
		id: string;
		name: string;
		sizeBytes?: number | undefined;
		status: 'queued' | 'uploading' | 'done' | 'error';
		// Upload progress of the file: a fraction from 0 to 1, or a percent from 0 to 100.
		progress?: number | undefined;
		error?: string | undefined;
		previewUrl?: string | undefined;
	}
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
		rules = undefined,
		upload = undefined,
		label,
		description,
		error,
		required = false,
		disabled = false,
		locale,
		labels = undefined,
		onOpen,
		files = undefined,
		multiple = undefined,
		onFilesSelected = undefined,
		onRemoveFile = undefined,
		onRetryFile = undefined,
		hintText = undefined,
		browseLabel = undefined,
		class: className = ''
	}: {
		// The file the record holds, or null for none. The single-file mode.
		value?: UploadedFile | null;
		rules?: UploadRules | undefined;
		// The consumer's upload. The item sends no request itself. It resolves with the stored file and rejects on failure. The single-file mode.
		upload?: ((file: File, hooks: FileUploadHooks) => Promise<UploadedFile>) | undefined;
		label: string;
		description?: string | undefined;
		// A refusal from the server, drawn as the field error when no local check fails.
		error?: string | undefined;
		required?: boolean | undefined;
		disabled?: boolean | undefined;
		// Locale of the size numbers.
		locale?: string | undefined;
		labels?: FileUploadLabels | undefined;
		// Draws an Open button for the held file when given.
		onOpen?: ((file: UploadedFile) => void) | undefined;
		// The queue of files. When given, the item is in queue mode and presents this list; the caller owns each upload.
		files?: readonly FileUploadQueueItem[] | undefined;
		// Lets the picker and the drop area take several files at once.
		multiple?: boolean | undefined;
		// Runs with the files chosen or dropped in queue mode.
		onFilesSelected?: ((files: File[]) => void) | undefined;
		// Draws a remove action on each queued file when given.
		onRemoveFile?: ((id: string) => void) | undefined;
		// Draws a retry action on each failed queued file when given.
		onRetryFile?: ((id: string) => void) | undefined;
		// Hint text under the queue drop area.
		hintText?: string | undefined;
		// Text of the browse button in queue mode. Defaults to the choose label.
		browseLabel?: string | undefined;
		class?: string | undefined;
	} = $props();

	const defaultLabels: FileUploadLabels = {
		choose: 'Choose file',
		replace: 'Replace',
		remove: 'Remove',
		cancel: 'Cancel',
		open: 'Open',
		undo: 'Undo',
		drop: 'Drop a file here, or choose one.',
		dropActive: 'Drop the file here.',
		noFile: 'No file',
		units: { B: 'B', KB: 'KB', MB: 'MB', GB: 'GB' },
		uploading: (percent) => `Uploading ${percent}%`,
		done: 'Done',
		uploadFailed: 'Upload failed',
		wrongType: (accepted) => `This file type is not accepted. Accepted: ${accepted}`,
		tooLarge: (maxSize) => `This file is larger than the maximum size of ${maxSize}.`,
		tooSmall: (minSize) => `This file is smaller than the minimum size of ${minSize}.`,
		empty: 'This file is empty.',
		removed: (name) => `${name} removed`
	};
	const resolvedLabels = $derived(labels ?? defaultLabels);
	const resolvedRules = $derived(rules ?? { accept: [], maxBytes: Number.MAX_SAFE_INTEGER });
	const queueMode = $derived(files !== undefined);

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
	const uploadError = $derived(status.kind === 'failed' ? resolvedLabels.uploadFailed : undefined);
	const shownError = $derived(refusalText ?? uploadError ?? error);
	const describedBy = $derived(
		[description !== undefined ? descriptionId : undefined, shownError !== undefined ? errorId : undefined]
			.filter((part) => part !== undefined)
			.join(' ') || undefined
	);

	function sizeLabel(bytes: number): string {
		const { value: amount, unit } = sizeText(bytes);
		return `${new Intl.NumberFormat(locale, { maximumFractionDigits: 1 }).format(amount)} ${resolvedLabels.units[unit]}`;
	}

	function refusalMessage(code: FileRefusalCode): string {
		if (code === 'wrong-type') return resolvedLabels.wrongType(resolvedRules.accept.join(', '));
		if (code === 'too-large') return resolvedLabels.tooLarge(sizeLabel(resolvedRules.maxBytes));
		if (code === 'too-small') return resolvedLabels.tooSmall(sizeLabel(resolvedRules.minBytes ?? 0));
		return resolvedLabels.empty;
	}

	function dispatch(event: UploadEvent): void {
		status = nextUploadStatus(status, event);
	}

	function chooseFile(file: File): void {
		notice = nextRemovalNotice(notice, { type: 'dismiss' });
		const check = validateFile(file, resolvedRules);
		if (!check.ok) {
			refusal = check.code;
			announcement = refusalMessage(check.code);
			return;
		}
		refusal = null;
		const uploadFn = upload;
		if (uploadFn === undefined) return;
		const current = ++runId;
		const controller = new AbortController();
		activeController = controller;
		pending = { name: file.name, size: file.size, type: file.type };
		lastAnnounced = 0;
		announcement = '';
		dispatch({ type: 'start' });
		uploadFn(file, {
			signal: controller.signal,
			onProgress(fraction) {
				if (current !== runId) return;
				dispatch({ type: 'progress', fraction });
				const quarter = announcedQuarter(lastAnnounced, fraction);
				if (quarter !== undefined) {
					lastAnnounced = quarter;
					announcement = resolvedLabels.uploading(quarter * 25);
				}
			}
		}).then(
			(stored) => {
				if (current !== runId) return;
				activeController = null;
				pending = null;
				value = stored;
				dispatch({ type: 'succeed' });
				announcement = resolvedLabels.done;
			},
			() => {
				if (current !== runId) return;
				activeController = null;
				pending = null;
				dispatch({ type: 'fail' });
				announcement = resolvedLabels.uploadFailed;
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

	function queuePercent(item: FileUploadQueueItem): number {
		const progress = item.progress;
		if (progress === undefined || !Number.isFinite(progress)) return 0;
		const percent = progress <= 1 ? progress * 100 : progress;
		return Math.min(100, Math.max(0, Math.round(percent)));
	}

	function queueStatusText(item: FileUploadQueueItem): string {
		if (item.status === 'uploading') return resolvedLabels.uploading(queuePercent(item));
		if (item.status === 'done') return resolvedLabels.done;
		if (item.status === 'error') return resolvedLabels.uploadFailed;
		return 'Queued';
	}

	function handleInput(event: Event & { currentTarget: HTMLInputElement }): void {
		const selected = Array.from(event.currentTarget.files ?? []);
		// Clearing the input lets the same file be chosen again after a refusal.
		event.currentTarget.value = '';
		if (queueMode) {
			if (selected.length > 0) onFilesSelected?.(selected);
			return;
		}
		const file = selected[0];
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
		const dropped = Array.from(event.dataTransfer?.files ?? []);
		if (queueMode) {
			if (dropped.length > 0) onFilesSelected?.(dropped);
			return;
		}
		const file = dropped[0];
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
		accept={acceptAttribute(resolvedRules.accept)}
		{multiple}
		{required}
		{disabled}
		aria-invalid={shownError !== undefined}
		aria-describedby={describedBy}
		onchange={handleInput}
	/>
	{#if queueMode && files !== undefined}
		<div class="grid min-w-0 gap-2" ondragover={handleDragOver} ondragleave={() => (dragging = false)} ondrop={handleDrop} role="presentation">
			<div
				data-dragging={dragging}
				class={cn(
					'flex min-w-0 flex-wrap items-center justify-between gap-3 rounded-md border p-4',
					dragging ? 'border-solid border-ring' : 'border-dashed border-input'
				)}
			>
				<p class="min-w-0 text-sm text-muted-foreground">{dragging ? resolvedLabels.dropActive : resolvedLabels.drop}</p>
				<Button
					variant="outline"
					class="min-h-11 md:min-h-8"
					disabled={disabled}
					aria-describedby={describedBy}
					onclick={() => fileInput?.click()}
				>
					{browseLabel ?? resolvedLabels.choose}
				</Button>
			</div>
			{#if hintText !== undefined}
				<FieldDescription>{hintText}</FieldDescription>
			{/if}
			{#if files.length > 0}
				<ul class="grid min-w-0 gap-2">
					{#each files as item (item.id)}
						<li class="flex min-w-0 flex-wrap items-center gap-2 rounded-md border border-input p-3">
							{#if item.previewUrl !== undefined && item.previewUrl !== ''}
								<img src={item.previewUrl} alt="" class="size-11 shrink-0 rounded-md object-cover" />
							{/if}
							<div class="min-w-0 flex-[1_1_12rem]">
								<p class="font-medium break-all">{item.name}</p>
								<p class="text-sm text-muted-foreground">
									{#if item.sizeBytes !== undefined}{sizeLabel(item.sizeBytes)}, {/if}{queueStatusText(item)}
								</p>
								{#if item.status === 'uploading'}
									<Progress class="mt-1" value={queuePercent(item)} max={100} aria-label={queueStatusText(item)} />
								{/if}
								{#if item.status === 'error' && item.error !== undefined}
									<p class="text-sm break-words text-destructive">{item.error}</p>
								{/if}
							</div>
							{#if item.status === 'error' && onRetryFile !== undefined}
								<Button
									variant="outline"
									size="sm"
									class="min-h-11 md:min-h-8"
									disabled={disabled}
									aria-label={`Retry ${item.name}`}
									onclick={() => onRetryFile?.(item.id)}
								>
									Retry
								</Button>
							{/if}
							{#if onRemoveFile !== undefined}
								<Button
									variant="ghost"
									size="sm"
									class="min-h-11 md:min-h-8"
									disabled={disabled}
									aria-label={`${resolvedLabels.remove} ${item.name}`}
									onclick={() => onRemoveFile?.(item.id)}
								>
									{resolvedLabels.remove}
								</Button>
							{/if}
						</li>
					{/each}
				</ul>
			{/if}
		</div>
	{:else}
	<div class="grid min-w-0 gap-2" ondragover={handleDragOver} ondragleave={() => (dragging = false)} ondrop={handleDrop} role="presentation">
		{#if shown !== null}
			<div class="flex min-w-0 flex-wrap items-center gap-2 rounded-md border border-input p-3">
				<div class="min-w-0 flex-[1_1_12rem]">
					<p class="font-medium break-all">{shown.name}</p>
					<p class="text-sm text-muted-foreground">
						{sizeLabel(shown.size)}{#if uploading}, {resolvedLabels.uploading(percent)}{:else if status.kind === 'done'}, {resolvedLabels.done}{/if}
					</p>
				</div>
				{#if uploading}
					<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" onclick={cancelUpload}>{resolvedLabels.cancel}</Button>
				{:else if value !== null}
					{#if onOpen !== undefined}
						<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={() => openFile()}>{resolvedLabels.open}</Button>
					{/if}
					<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={() => fileInput?.click()}>{resolvedLabels.replace}</Button>
					<Button variant="ghost" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={removeFile}>{resolvedLabels.remove}</Button>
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
				<p class="min-w-0 text-sm text-muted-foreground">{dragging ? resolvedLabels.dropActive : resolvedLabels.drop}</p>
				<Button
					variant="outline"
					class="min-h-11 md:min-h-8"
					disabled={disabled}
					aria-describedby={describedBy}
					onclick={() => fileInput?.click()}
				>
					{resolvedLabels.choose}
				</Button>
			</div>
		{/if}
		{#if uploading}
			<Progress value={percent} max={100} aria-label={resolvedLabels.uploading(percent)} />
		{/if}
	</div>
	{/if}
	{#if shownError !== undefined}
		<FieldError id={errorId}>{shownError}</FieldError>
	{/if}
	<p class="sr-only" aria-live="polite">{announcement}</p>
	<div class="text-sm" aria-live="polite">
		{#if notice.kind === 'removed'}
			<p class="flex flex-wrap items-center gap-2">
				<span class="min-w-0 break-all">{resolvedLabels.removed(notice.file.name)}</span>
				<Button variant="link" size="sm" class="min-h-11 md:min-h-8" disabled={disabled} onclick={undoRemove}>{resolvedLabels.undo}</Button>
			</p>
		{/if}
	</div>
</Field>
