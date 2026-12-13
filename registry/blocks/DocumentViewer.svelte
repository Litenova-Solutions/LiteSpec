<script lang="ts" module>
	import type { SizeUnits } from './document-viewer-helpers.js';

	export type { SizeUnits };

	/** One carried document: its name, its media type, its address and, when known, its size in bytes. */
	export interface DocumentViewerDocument {
		name: string;
		mediaType: string;
		url: string;
		sizeBytes?: number;
	}

	/** The state drawn. none: no document; loading: the document is on its way; unavailable: it cannot be drawn; ready: it is drawn. */
	export type DocumentViewerState = 'ready' | 'loading' | 'unavailable' | 'none';

	/** Every visible word of the viewer. The consumer supplies them localized. */
	export interface DocumentViewerLabels {
		title: string;
		open: string;
		download: string;
		zoomIn: string;
		zoomOut: string;
		fit: string;
		loading: string;
		none: { title: string; description: string };
		unavailable: { title: string; description: string; retry: string };
		/** Text under the file card for a type that has no preview, and text in the PDF fallback when the object cannot draw. */
		fallback: { pdf: string; file: string };
		units: SizeUnits;
	}
</script>

<script lang="ts">
	import DownloadIcon from '@lucide/svelte/icons/download';
	import ExternalLinkIcon from '@lucide/svelte/icons/external-link';
	import FileTextIcon from '@lucide/svelte/icons/file-text';
	import Maximize2Icon from '@lucide/svelte/icons/maximize-2';
	import ZoomInIcon from '@lucide/svelte/icons/zoom-in';
	import ZoomOutIcon from '@lucide/svelte/icons/zoom-out';
	import type { Snippet } from 'svelte';
	import { Button, buttonVariants } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import {
		ZOOM_FIT,
		documentKindOf,
		isSafeDocumentUrl,
		normalizeMediaType,
		sizeTextOf,
		zoomIn,
		zoomOut
	} from './document-viewer-helpers.js';

	let {
		document: documentFile = null,
		state: requestedState = undefined,
		labels,
		onRetry = undefined,
		onOpen = undefined,
		actions = undefined,
		class: className = ''
	}: {
		// The carried document, or null for none.
		document?: DocumentViewerDocument | null;
		// Derived from the document when omitted: none for null, ready otherwise. A ready state with no document draws none.
		state?: DocumentViewerState | undefined;
		labels: DocumentViewerLabels;
		onRetry?: (() => void) | undefined;
		onOpen?: (() => void) | undefined;
		// The consumer's action in the none state, such as attaching a document.
		actions?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	// The address whose image failed to load. The viewer draws it as unavailable.
	let failedUrl = $state<string | null>(null);
	let zoom = $state(ZOOM_FIT);
	let scroller = $state<HTMLElement | null>(null);
	let canScroll = $state(false);

	const effectiveState = $derived<DocumentViewerState>(requestedState ?? (documentFile === null ? 'none' : 'ready'));

	const shown = $derived.by<DocumentViewerState>(() => {
		if (effectiveState !== 'ready') return effectiveState;
		if (documentFile === null) return 'none';
		if (!isSafeDocumentUrl(documentFile.url) || failedUrl === documentFile.url) return 'unavailable';
		return 'ready';
	});

	const kind = $derived(documentFile === null ? 'file' : documentKindOf(documentFile.mediaType));
	const typeText = $derived(documentFile === null ? '' : normalizeMediaType(documentFile.mediaType));
	const sizeText = $derived(documentFile === null ? null : sizeTextOf(documentFile.sizeBytes, labels.units));
	// The region attributes apply only when the image scrolls: a focusable region named by the document.
	const scrollRegion = $derived(canScroll && documentFile !== null ? { role: 'region', tabindex: 0, 'aria-label': documentFile.name } : {});
	const zoomable = $derived(shown === 'ready' && kind === 'image');

	// A scrollable image is a focusable region named by the document; an image that fits is not.
	function measure(): void {
		if (scroller === null) {
			canScroll = false;
			return;
		}
		canScroll = scroller.scrollHeight > scroller.clientHeight || scroller.scrollWidth > scroller.clientWidth;
	}

	function markFailed(): void {
		if (documentFile !== null) failedUrl = documentFile.url;
	}

	$effect(() => {
		// Re-measure when the drawn size or the document changes.
		void zoom;
		void shown;
		void documentFile;
		void scroller;
		measure();
	});
</script>

<svelte:window onresize={measure} />

<section
	class={cn('@container flex min-w-0 flex-col gap-3', className)}
	aria-label={labels.title}
	aria-busy={shown === 'loading'}
>
	<div class="flex min-w-0 flex-wrap items-center justify-between gap-2">
		<p class="min-w-0 break-words font-medium">{labels.title}</p>
		<div class="flex min-w-0 flex-wrap items-center gap-1">
			{#if zoomable}
				<Button variant="ghost" size="icon" class="size-11 @md:size-8" aria-label={labels.zoomOut} onclick={() => (zoom = zoomOut(zoom))}>
					<ZoomOutIcon aria-hidden="true" />
				</Button>
				<span class="min-w-12 text-center text-sm tabular-nums" aria-live="polite">{zoom}%</span>
				<Button variant="ghost" size="icon" class="size-11 @md:size-8" aria-label={labels.zoomIn} onclick={() => (zoom = zoomIn(zoom))}>
					<ZoomInIcon aria-hidden="true" />
				</Button>
				<Button variant="ghost" size="icon" class="size-11 @md:size-8" aria-label={labels.fit} onclick={() => (zoom = ZOOM_FIT)}>
					<Maximize2Icon aria-hidden="true" />
				</Button>
			{/if}
			{#if shown === 'ready' && documentFile !== null}
				<Button
					variant="outline"
					size="sm"
					class="min-h-11 @md:min-h-7"
					href={documentFile.url}
					target="_blank"
					rel="noopener noreferrer"
					onclick={() => onOpen?.()}
				>
					<ExternalLinkIcon aria-hidden="true" />
					{labels.open}
				</Button>
				<Button variant="outline" size="sm" class="min-h-11 @md:min-h-7" href={documentFile.url} download={documentFile.name}>
					<DownloadIcon aria-hidden="true" />
					{labels.download}
				</Button>
			{/if}
		</div>
	</div>

	<!-- One frame in every state, so the page does not move when the document arrives. -->
	<div class="relative aspect-[4/3] min-h-80 w-full min-w-0 overflow-hidden rounded-md border bg-muted">
		{#if shown === 'loading'}
			<div class="absolute inset-0 p-4">
				<Skeleton class="h-full w-full" />
				<span class="sr-only">{labels.loading}</span>
			</div>
		{:else if shown === 'none'}
			<div class="absolute inset-0 flex flex-col items-center justify-center gap-3 overflow-hidden p-4 text-center">
				<FileTextIcon aria-hidden="true" class="size-8 text-muted-foreground" />
				<p class="max-w-full break-words font-medium">{labels.none.title}</p>
				<p class="max-w-prose break-words text-sm text-muted-foreground">{labels.none.description}</p>
				{#if actions !== undefined}
					<div class="flex max-w-full flex-wrap justify-center gap-2">
						{@render actions()}
					</div>
				{/if}
			</div>
		{:else if shown === 'unavailable'}
			<div class="absolute inset-0 flex flex-col items-center justify-center gap-3 overflow-hidden p-4 text-center">
				<p class="max-w-full break-words font-medium">{labels.unavailable.title}</p>
				<p class="max-w-prose break-words text-sm text-muted-foreground">{labels.unavailable.description}</p>
				{#if onRetry !== undefined}
					<Button variant="outline" size="sm" class="min-h-11 @md:min-h-7" onclick={() => onRetry?.()}>{labels.unavailable.retry}</Button>
				{/if}
			</div>
		{:else if documentFile !== null}
			{#if kind === 'image'}
				<div
					bind:this={scroller}
					class="absolute inset-0 overflow-auto"
					{...scrollRegion}
				>
					<img
						src={documentFile.url}
						alt={documentFile.name}
						loading="lazy"
						style={zoom === ZOOM_FIT ? undefined : `width: ${zoom}%`}
						class={cn('mx-auto block h-auto', zoom === ZOOM_FIT ? 'max-h-full max-w-full' : 'max-w-none')}
						onload={measure}
						onerror={markFailed}
					/>
				</div>
			{:else if kind === 'pdf'}
				<object
					data={documentFile.url}
					type="application/pdf"
					aria-label={documentFile.name}
					class="absolute inset-0 h-full w-full"
				>
					<div class="flex h-full flex-col items-center justify-center gap-3 p-6 text-center">
						<p class="text-sm text-muted-foreground">{labels.fallback.pdf}</p>
						<a
							class={cn(buttonVariants({ variant: 'outline', size: 'sm' }), 'min-h-11 @md:min-h-7')}
							href={documentFile.url}
							target="_blank"
							rel="noopener noreferrer"
						>
							{labels.open}
						</a>
					</div>
				</object>
			{:else}
				<div class="absolute inset-0 flex flex-col items-center justify-center gap-1 overflow-hidden p-4 text-center">
					<p class="line-clamp-3 max-w-full break-all font-medium" title={documentFile.name}>{documentFile.name}</p>
					{#if typeText !== ''}
						<p class="max-w-full break-all text-sm text-muted-foreground">{typeText}</p>
					{/if}
					{#if sizeText !== null}
						<p class="text-sm tabular-nums text-muted-foreground">{sizeText}</p>
					{/if}
					<p class="max-w-prose break-words text-sm text-muted-foreground">{labels.fallback.file}</p>
				</div>
			{/if}
		{/if}
	</div>
</section>
