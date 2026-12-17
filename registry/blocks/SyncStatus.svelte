<script lang="ts" module>
	import type { SyncState } from './check-in-helpers.js';

	export type { SyncState };

	// Words the item draws. The consumer supplies them localized.
	export type SyncStatusLabels = {
		online: string;
		offline: string;
		syncing: string;
		failed: string;
		// Text of the pending count, such as 3 pending.
		pending: (count: number) => string;
		// Text of the button that sends the failed entries again.
		retry: string;
	};
</script>

<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import LoaderCircleIcon from '@lucide/svelte/icons/loader-circle';
	import WifiOffIcon from '@lucide/svelte/icons/wifi-off';
	import { cn } from '#lib/utils.js';

	let {
		state,
		pending,
		labels,
		onRetry = undefined,
		class: className = ''
	}: {
		state: SyncState;
		// Entries waiting for the sync. Drawn as text beside the state word.
		pending: number;
		labels: SyncStatusLabels;
		// Runs when the Retry button of the failed state is pressed. The button is drawn only in the failed state.
		onRetry?: (() => void) | undefined;
		class?: string | undefined;
	} = $props();

	const word = $derived(
		state === 'online'
			? labels.online
			: state === 'offline'
				? labels.offline
				: state === 'syncing'
					? labels.syncing
					: labels.failed
	);
</script>

<div class={cn('flex flex-wrap items-center gap-x-3 gap-y-2 min-w-0', className)}>
	<!-- The state word alone is the live region: a change of the pending count is read with the next change of state, not on its own. -->
	<p role="status" class="flex min-w-0 items-center gap-2 font-medium break-words">
		{#if state === 'online'}
			<CircleCheckIcon class="size-4 shrink-0" aria-hidden="true" />
		{:else if state === 'offline'}
			<WifiOffIcon class="size-4 shrink-0" aria-hidden="true" />
		{:else if state === 'syncing'}
			<LoaderCircleIcon class="size-4 shrink-0 animate-spin motion-reduce:animate-none" aria-hidden="true" />
		{:else}
			<CircleXIcon class="size-4 shrink-0 text-destructive" aria-hidden="true" />
		{/if}
		{word}
	</p>
	<p class="text-sm tabular-nums text-muted-foreground">{labels.pending(pending)}</p>
	{#if state === 'failed' && onRetry !== undefined}
		<Button variant="outline" size="sm" class="min-h-11 md:min-h-8" onclick={() => onRetry?.()}>{labels.retry}</Button>
	{/if}
</div>
