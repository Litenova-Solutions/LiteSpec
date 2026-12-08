<script lang="ts">
	import StatusBadge from '#blocks/StatusBadge.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();
</script>

<div class="flex flex-wrap items-center gap-2">
	<StatusBadge label="Pending" tone="neutral" />
	<StatusBadge label="Approved" tone="positive" />
	<StatusBadge
		label={stress ? 'Needs review from the workspace owner before it can continue' : 'Needs review'}
		tone="caution"
	/>
	<StatusBadge label="Rejected" tone="destructive" />
	<StatusBadge label="Scheduled" tone="info" />
	<StatusBadge label="Plain" tone="neutral" showIcon={false} />
</div>
