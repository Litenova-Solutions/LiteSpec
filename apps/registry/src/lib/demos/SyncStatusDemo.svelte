<script lang="ts">
	import SyncStatus, { type SyncStatusLabels } from '#blocks/SyncStatus.svelte';
	import type { SyncState } from '#blocks/check-in-helpers.js';
	import type { DemoProps } from './types.js';

	let { locale = 'en' }: DemoProps = $props();

	const english: SyncStatusLabels = {
		online: 'Online',
		offline: 'Offline',
		syncing: 'Syncing',
		failed: 'Sync failed',
		pending: (count) => `${count} pending`,
		retry: 'Retry'
	};

	const dutch: SyncStatusLabels = {
		online: 'Online',
		offline: 'Offline',
		syncing: 'Synchroniseren',
		failed: 'Synchroniseren mislukt',
		pending: (count) => `${count} wachtend`,
		retry: 'Opnieuw proberen'
	};

	const labels = $derived(locale === 'nl' ? dutch : english);

	// Every state with its pending count: none, one, a dozen and the largest count the desk shows.
	const rows: { state: SyncState; pending: number }[] = [
		{ state: 'online', pending: 0 },
		{ state: 'offline', pending: 1 },
		{ state: 'syncing', pending: 12 },
		{ state: 'failed', pending: 999 }
	];

	let retries = $state(0);
</script>

<div class="grid gap-4 text-start">
	{#each rows as row (row.state)}
		<SyncStatus
			state={row.state}
			pending={row.pending}
			{labels}
			onRetry={row.state === 'failed' ? () => (retries += 1) : undefined}
		/>
	{/each}
	<p class="text-sm text-muted-foreground" aria-live="polite">Retries requested: {retries}</p>
</div>
