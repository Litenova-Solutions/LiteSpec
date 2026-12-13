<script lang="ts" module>
	export interface HoldTimerLabels {
		title: string;
		// The phase text while the hold runs, with its clock, such as "0:45 left".
		remaining: (clock: string) => string;
		// The phase text in the warning window, with its clock, such as "Less than a minute left: 0:45".
		warning: (clock: string) => string;
		expired: string;
		extend: string;
		extending: string;
		// Text drawn in the warning window when the consumer gives no extend action, so the missing button never reads as a broken one. Defaults to a fixed sentence.
		cannotExtend?: string | undefined;
	}
</script>

<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import {
		holdAnnouncementOf,
		holdClockText,
		holdPhaseOf,
		holdRemainingOf,
		DEFAULT_WARN_AT_SECONDS,
		type HoldAnnouncement
	} from './hold-timer-helpers.js';

	let {
		expiresAt,
		labels,
		warnAtSeconds = DEFAULT_WARN_AT_SECONDS,
		onExpire,
		onExtend,
		extendError,
		now = () => Date.now(),
		class: className = ''
	}: {
		// The expiry as an ISO instant with an offset.
		expiresAt: string;
		labels: HoldTimerLabels;
		// Seconds before expiry at which the warning window opens. A whole number of one or more.
		warnAtSeconds?: number | undefined;
		// Runs once when the hold expires. It runs again only after a new expiry is given.
		onExpire?: (() => void) | undefined;
		// Asks for more time. The item never extends the hold by itself; it draws the button in the warning window only.
		onExtend?: (() => void | Promise<void>) | undefined;
		// Text shown beside the extend button when the extension was refused.
		extendError?: string | undefined;
		// The current instant in milliseconds. A test or demo drives time through it.
		now?: (() => number) | undefined;
		class?: string | undefined;
	} = $props();

	// The instant the clock reads. NaN until the first tick. Nothing reads the clock before mount, so the server draw and the first client draw are the same: mounting replaces the placeholder with the clock.
	let instant = $state(Number.NaN);
	let mounted = $state(false);
	let extending = $state(false);
	let expiryReported = false;

	const remaining = $derived(mounted && !Number.isNaN(instant) ? holdRemainingOf(expiresAt, instant) : null);
	const phase = $derived(remaining === null ? null : holdPhaseOf(remaining, warnAtSeconds));
	const clock = $derived(remaining === null ? '' : holdClockText(remaining));
	const announcement = $derived<HoldAnnouncement | null>(
		remaining === null ? null : holdAnnouncementOf(remaining, warnAtSeconds)
	);
	const phaseText = $derived(remaining === null ? '' : phase === 'warning' ? labels.warning(clock) : labels.remaining(clock));
	const announcementText = $derived.by(() => {
		if (announcement === null) return '';
		if (announcement === 'expired') return labels.expired;
		return labels.warning(clock);
	});

	// One tick a second, and a refresh when the tab returns, so the clock reads the instant and never counts ticks.
	$effect(() => {
		mounted = true;
		const tick = () => {
			instant = now();
		};
		tick();
		const id = setInterval(tick, 1000);
		const onVisible = () => {
			if (document.visibilityState === 'visible') tick();
		};
		document.addEventListener('visibilitychange', onVisible);
		return () => {
			clearInterval(id);
			document.removeEventListener('visibilitychange', onVisible);
		};
	});

	$effect(() => {
		if (phase === 'expired') {
			if (!expiryReported) {
				expiryReported = true;
				onExpire?.();
			}
		} else {
			expiryReported = false;
		}
	});

	async function extend() {
		if (!onExtend || extending) return;
		extending = true;
		try {
			await onExtend();
		} finally {
			extending = false;
		}
	}
</script>

<div class={cn('@container flex min-w-0 flex-col gap-tight', className)}>
	<p class="min-w-0 break-words text-sm text-muted-foreground">{labels.title}</p>
	{#if remaining === null}
		<div role="timer" aria-hidden="true" class="text-2xl font-semibold tabular-nums">&nbsp;</div>
	{:else if phase === 'expired'}
		<div role="timer" class="text-2xl font-semibold">{labels.expired}</div>
	{:else}
		<div role="timer" aria-label={phaseText} class="text-2xl font-semibold tabular-nums">{clock}</div>
		<p class="text-sm">{phaseText}</p>
	{/if}
	{#if phase === 'warning'}
		{#if onExtend !== undefined}
			<div class="flex flex-wrap items-center gap-2">
				<Button variant="outline" size="sm" class="min-h-11 @md:min-h-8" disabled={extending} onclick={extend}>
					{extending ? labels.extending : labels.extend}
				</Button>
				{#if extendError !== undefined && extendError !== ''}
					<p role="alert" class="text-sm text-destructive">{extendError}</p>
				{/if}
			</div>
		{:else}
			<p class="text-sm text-muted-foreground">{labels.cannotExtend ?? 'This hold cannot be extended.'}</p>
		{/if}
	{/if}
	<p role="status" class="sr-only">{announcementText}</p>
</div>
