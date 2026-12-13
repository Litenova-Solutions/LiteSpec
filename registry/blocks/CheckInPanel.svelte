<script lang="ts" module>
	import type {
		CheckInOutcome,
		CheckInOutcomeTone,
		CheckInResult,
		OfflineMode,
		OfflineVerdict,
		PendingEntry
	} from './check-in-helpers.js';
	import type { SyncStatusLabels } from './SyncStatus.svelte';

	export type { CheckInOutcome, CheckInOutcomeTone, CheckInResult, OfflineMode, OfflineVerdict, PendingEntry };
	export type { SyncStatusLabels };

	// Words the item draws. The consumer supplies them localized; the functions take the values and draw the text.
	export type CheckInPanelLabels = {
		// Accessible name of the panel region. It is not drawn.
		caption: string;
		// Label, placeholder and submit text of the manual search field.
		field: string;
		placeholder: string;
		submit: string;
		// Text of the button that opens the camera. Drawn only where the browser offers the barcode detector.
		scan: string;
		// Heading of the camera dialog, its hint, its close button and the message of a camera that is not available.
		scanTitle: string;
		scanHint: string;
		scanClose: string;
		cameraDenied: string;
		// Heading of the recent list and its text when no check was made.
		recent: string;
		noRecent: string;
		// The word of each result kind, and of each custom outcome id, drawn with its icon so the kind never rests on colour alone.
		words: Record<string, string>;
		// Text of each result. A not-found code draws its own text; a queued code is not drawn as admitted.
		admitted: (name: string, detail?: string) => string;
		alreadyAdmitted: (at: string, by?: string) => string;
		notFound: (code: string) => string;
		refused: (reason: string) => string;
		failed: string;
		queued: (code: string) => string;
		// Text of a code a verified local manifest admitted while offline, still waiting for sync. Drawn only in manifest mode with a verdict.
		offlineAdmitted?: ((code: string) => string) | undefined;
		// Text of a code the local manifest already holds while offline. Drawn only in manifest mode with a verdict.
		offlineDuplicate?: ((code: string) => string) | undefined;
		// Text of a custom outcome, given its id and its detail. Drawn only for the custom kind.
		customOutcome?: ((id: string, detail: string | undefined) => string) | undefined;
		// Labels of the sync line.
		sync: SyncStatusLabels;
	};

	// The word of the cache of recent checks: each one a code as entered and its result.
	export type CheckInRecent = { id: string; code: string; result: CheckInResult };

	// The barcode detector the camera reads frames with. Only detect is used.
	export type BarcodeDetectorLike = new (options?: { formats?: string[] }) => {
		detect: (source: HTMLVideoElement) => Promise<{ rawValue: string }[]>;
	};
</script>

<script lang="ts">
	import { onDestroy } from 'svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import * as Field from '#lib/components/ui/field/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { cn } from '#lib/utils.js';
	import StatusBadge from './StatusBadge.svelte';
	import SyncStatus from './SyncStatus.svelte';
	import {
		enqueueEntry,
		isScanAvailable,
		normalizeCode,
		offlineResultOf,
		statusToneOfOutcomeTone,
		syncSummaryOf
	} from './check-in-helpers.js';
	import type { StatusTone } from './status-tone.js';

	let {
		lookup,
		online,
		pending,
		onEnqueue,
		onRetry = undefined,
		syncing = false,
		failedIds = [],
		scanSupported = undefined,
		onScan = undefined,
		offlineMode = 'queue',
		offlineVerdict = undefined,
		outcomeTone = undefined,
		labels,
		now = () => Date.now(),
		scanEnv = globalThis as { BarcodeDetector?: unknown },
		class: className = ''
	}: {
		// Looks a code up on the server. A rejected lookup draws the failed result.
		lookup: (code: string) => Promise<CheckInOutcome>;
		// Whether the desk reaches the server. The route supplies it from its own probe; the panel reads no network.
		online: boolean;
		// Checks made while offline, waiting for the sync.
		pending: readonly PendingEntry[];
		// Called with the code when a check is made while offline. The route keeps the entry.
		onEnqueue: (entry: PendingEntry) => void;
		onRetry?: (() => void) | undefined;
		syncing?: boolean | undefined;
		// Ids of the entries the last sync refused.
		failedIds?: readonly string[] | undefined;
		// Asserts that scanning works, so the Scan button is drawn even where the browser names no barcode detector. Pair it with onScan for a custom decoder.
		scanSupported?: boolean | undefined;
		// Scans one code with a decoder the caller owns, such as a QR decoder over the camera stream. Resolves the code as read, or null when the scan ends without one. The panel checks a resolved code as a scanned code.
		onScan?: (() => Promise<string | null>) | undefined;
		// How checks made while offline read: queued unverified, or judged by a verified local manifest. Defaults to queue.
		offlineMode?: OfflineMode | undefined;
		// The verdict of the verified local manifest for one normalized code, or null when the manifest gives none. Read only in manifest mode.
		offlineVerdict?: ((code: string) => OfflineVerdict | null) | undefined;
		// The tone family of a result kind, or of a custom outcome id, overriding the default tone. A custom outcome without an entry reads as a decision.
		outcomeTone?: Record<string, CheckInOutcomeTone> | undefined;
		labels: CheckInPanelLabels;
		// The current instant in epoch milliseconds. A test or the demo drives it.
		now?: (() => number) | undefined;
		// The global object the barcode detector is read from. The demo passes a fake one.
		scanEnv?: { BarcodeDetector?: unknown } | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const fieldId = `${uid}-field`;
	const RECENT_LIMIT = 8;
	const SCAN_INTERVAL_MS = 250;

	const toneOf: Record<string, StatusTone> = {
		admitted: 'positive',
		'already-admitted': 'info',
		'not-found': 'caution',
		refused: 'destructive',
		failed: 'destructive',
		queued: 'info',
		'offline-admitted': 'positive',
		'offline-duplicate': 'caution',
		custom: 'caution'
	};

	let entered = $state('');
	let busy = $state(false);
	let result = $state<CheckInRecent | null>(null);
	let recent = $state<CheckInRecent[]>([]);
	let entrySeq = 0;
	let scanDialog = $state<HTMLDialogElement | null>(null);
	let video = $state<HTMLVideoElement | null>(null);
	let scanButton = $state<HTMLButtonElement | null>(null);
	let input = $state<HTMLInputElement | null>(null);
	let cameraDenied = $state(false);
	let stream: MediaStream | null = null;
	let scanTimer: ReturnType<typeof setInterval> | undefined;
	let scanning = false;

	const scanAvailable = $derived(
		isScanAvailable(scanEnv ?? (globalThis as { BarcodeDetector?: unknown }), { scanSupported, onScan })
	);
	const summary = $derived(syncSummaryOf(pending, online, syncing, failedIds));

	function wordOf(item: CheckInRecent): string {
		const result = item.result;
		if (result.kind === 'custom') {
			return labels.words[result.id] ?? result.detail ?? result.id;
		}
		return labels.words[result.kind] ?? result.kind;
	}

	function statusToneOf(item: CheckInRecent): StatusTone {
		const result = item.result;
		if (result.kind === 'custom') {
			const tone = result.tone ?? outcomeTone?.[result.id];
			return statusToneOfOutcomeTone(tone ?? 'decision');
		}
		const override = outcomeTone?.[result.kind];
		if (override !== undefined) {
			return statusToneOfOutcomeTone(override);
		}
		return toneOf[result.kind] ?? 'neutral';
	}

	function outcomeText(code: string, outcome: CheckInResult): string {
		switch (outcome.kind) {
			case 'admitted':
				return labels.admitted(outcome.name, outcome.detail);
			case 'already-admitted':
				return labels.alreadyAdmitted(outcome.at, outcome.by);
			case 'not-found':
				return labels.notFound(code);
			case 'refused':
				return labels.refused(outcome.reason);
			case 'failed':
				return labels.failed;
			case 'queued':
				return labels.queued(outcome.code);
			case 'offline-admitted':
				return labels.offlineAdmitted !== undefined
					? labels.offlineAdmitted(outcome.code)
					: `${labels.words['offline-admitted'] ?? 'offline-admitted'}: ${outcome.code}`;
			case 'offline-duplicate':
				return labels.offlineDuplicate !== undefined
					? labels.offlineDuplicate(outcome.code)
					: `${labels.words['offline-duplicate'] ?? 'offline-duplicate'}: ${outcome.code}`;
			case 'custom':
				return labels.customOutcome !== undefined
					? labels.customOutcome(outcome.id, outcome.detail)
					: (outcome.detail ?? labels.words[outcome.id] ?? outcome.id);
		}
	}

	function remember(code: string, outcome: CheckInResult): void {
		const item: CheckInRecent = { id: `${now()}-${entrySeq++}`, code, result: outcome };
		result = item;
		recent = [item, ...recent].slice(0, RECENT_LIMIT);
	}

	async function check(raw: string, fromScan = false): Promise<void> {
		const code = normalizeCode(raw);
		if (busy || code === '') return;
		const shown = raw.trim();
		if (!online) {
			const entry: PendingEntry = { id: `${now()}-${entrySeq}`, code, at: new Date(now()).toISOString() };
			if (enqueueEntry(pending, entry) !== pending) {
				onEnqueue(entry);
			}
			const verdict = offlineMode === 'manifest' ? (offlineVerdict?.(code) ?? null) : null;
			remember(shown, offlineResultOf(offlineMode, verdict, shown));
			entered = '';
			return;
		}
		busy = true;
		let outcome: CheckInOutcome;
		try {
			outcome = await lookup(code);
		} catch {
			outcome = { kind: 'failed' };
		}
		busy = false;
		remember(shown, outcome);
		if (outcome.kind === 'not-found' || outcome.kind === 'failed') {
			input?.select();
		} else {
			entered = '';
			// A scan keeps focus on the Scan button that opened the camera; a typed check moves it to the field.
			if (!fromScan) input?.focus();
		}
	}

	function handleSubmit(event: SubmitEvent): void {
		event.preventDefault();
		void check(entered);
	}

	function stopCamera(): void {
		if (scanTimer !== undefined) clearInterval(scanTimer);
		scanTimer = undefined;
		stream?.getTracks().forEach((track) => track.stop());
		stream = null;
		if (video !== null) video.srcObject = null;
	}

	async function startCamera(): Promise<void> {
		cameraDenied = false;
		try {
			stream = (await navigator.mediaDevices?.getUserMedia({ video: { facingMode: 'environment' } })) ?? null;
			if (video !== null && stream !== null) video.srcObject = stream;
		} catch {
			cameraDenied = true;
		}
		// The dialog may have closed while the camera was being asked for: then nothing starts.
		if (scanDialog === null || !scanDialog.open) {
			stopCamera();
			return;
		}
		// The detector reads whatever the video shows. With no camera it reads nothing, so manual search keeps working.
		// With no barcode detector and no custom scanner the preview alone cannot read a code, so no scan starts.
		const Detector = scanEnv?.BarcodeDetector as BarcodeDetectorLike | undefined;
		if (typeof Detector !== 'function') {
			return;
		}
		const detector = new Detector({ formats: ['qr_code', 'code_128', 'code_39', 'ean_13'] });
		scanTimer = setInterval(() => {
			if (scanning || video === null) return;
			scanning = true;
			detector
				.detect(video)
				.then((codes) => {
					const first = codes[0];
					if (first === undefined || scanTimer === undefined) return;
					scanDialog?.close();
					void check(first.rawValue, true);
				})
				.catch(() => undefined)
				.finally(() => {
					scanning = false;
				});
		}, SCAN_INTERVAL_MS);
	}

	function openScanner(): void {
		if (scanDialog === null || scanDialog.open) return;
		scanDialog.showModal();
		void startCamera();
	}

	async function runCustomScan(): Promise<void> {
		if (busy || onScan === undefined) return;
		let scanned: string | null;
		try {
			scanned = await onScan();
		} catch {
			scanned = null;
		}
		if (scanned !== null) {
			await check(scanned, true);
		}
	}

	function handleScanButton(): void {
		if (onScan !== undefined) {
			void runCustomScan();
			return;
		}
		openScanner();
	}

	function handleDialogClose(): void {
		stopCamera();
		scanButton?.focus();
	}

	onDestroy(() => {
		stopCamera();
		if (scanDialog?.open) scanDialog.close();
	});
</script>

{#snippet resultCard(item: CheckInRecent)}
	<StatusBadge label={wordOf(item)} tone={statusToneOf(item)} labelMode="wrap" class="h-auto py-1 text-base" />
	<p class="min-w-0 break-words text-base">{outcomeText(item.code, item.result)}</p>
{/snippet}

<section aria-label={labels.caption} class={cn('flex min-h-dvh min-w-0 flex-col gap-4 p-4 text-start', className)}>
	<form class="grid gap-3" onsubmit={handleSubmit}>
		<Field.Field class="min-w-0">
			<Field.Label for={fieldId}>{labels.field}</Field.Label>
			<div class="flex min-w-0 gap-2">
				<Input
					id={fieldId}
					bind:ref={input}
					bind:value={entered}
					type="text"
					autocomplete="off"
					autocapitalize="characters"
					spellcheck={false}
					placeholder={labels.placeholder}
					class="h-11 min-w-0 flex-1 text-base md:h-9 md:text-sm"
				/>
				<Button type="submit" class="h-11 shrink-0 md:h-9" aria-busy={busy}>{labels.submit}</Button>
			</div>
		</Field.Field>
	</form>

	{#if scanAvailable}
		<Button
			variant="outline"
			size="lg"
			class="min-h-11 w-full md:min-h-9"
			bind:ref={scanButton}
			onclick={handleScanButton}
		>
			{labels.scan}
		</Button>
		<dialog
			bind:this={scanDialog}
			class="m-auto w-[min(92vw,28rem)] rounded-lg border bg-background p-4 text-start backdrop:bg-black/60"
			aria-labelledby="check-in-scan-title"
			onclose={handleDialogClose}
		>
			<div class="grid gap-3">
				<h2 id="check-in-scan-title" class="text-base font-semibold">{labels.scanTitle}</h2>
				<p class="text-sm text-muted-foreground">{labels.scanHint}</p>
				<video bind:this={video} autoplay playsinline muted class="aspect-square w-full rounded-md bg-muted object-cover" aria-label={labels.scanTitle}></video>
				{#if cameraDenied}
					<p class="text-sm text-destructive" role="alert">{labels.cameraDenied}</p>
				{/if}
				<Button variant="outline" class="min-h-11 md:min-h-9" onclick={() => scanDialog?.close()}>{labels.scanClose}</Button>
			</div>
		</dialog>
	{/if}

	<div role="status" class={cn('grid min-h-24 min-w-0 content-start gap-2 rounded-lg', result !== null && 'border p-4')}>
		{#if result !== null}
			{@render resultCard(result)}
		{/if}
	</div>

	<SyncStatus state={summary.state} pending={summary.pending} labels={labels.sync} onRetry={onRetry} />

	<section class="grid min-w-0 gap-2">
		<h2 class="text-sm font-semibold">{labels.recent}</h2>
		{#if recent.length === 0}
			<p class="text-sm text-muted-foreground">{labels.noRecent}</p>
		{:else}
			<ol class="grid gap-2">
				{#each recent as item (item.id)}
					<li class="flex min-w-0 flex-wrap items-center justify-between gap-2 text-sm">
						<span class="min-w-0 break-all font-mono">{item.code}</span>
						<StatusBadge label={wordOf(item)} tone={statusToneOf(item)} />
					</li>
				{/each}
			</ol>
		{/if}
	</section>
</section>
