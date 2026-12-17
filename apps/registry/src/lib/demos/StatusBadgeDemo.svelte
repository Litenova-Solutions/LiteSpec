<script lang="ts">
	import StatusBadge from '#blocks/StatusBadge.svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();
</script>

<div class="max-w-md space-y-2">
	<div class="flex flex-wrap items-center gap-2">
		<StatusBadge label="Pending" tone="neutral" />
		<StatusBadge label="Approved" tone="positive" />
		<StatusBadge label="Rejected" tone="destructive" />
		<StatusBadge label="Scheduled" tone="info" />
		<StatusBadge label="Plain" tone="neutral" showIcon={false} />
	</div>
	<div class="flex flex-wrap items-center gap-2">
		<StatusBadge
			label={stress ? 'Needs review from the workspace owner before it can continue' : 'Needs review'}
			tone="caution"
			labelMode="truncate"
		/>
	</div>
	<div class="flex flex-wrap items-center gap-2">
		<StatusBadge
			label={stress ? 'Needs review from the workspace owner before it can continue' : 'Needs review'}
			tone="caution"
			labelMode="wrap"
		/>
	</div>
	<p class="text-sm text-muted-foreground">
		The truncate badge cuts its long label to the container width. The wrap badge shows the full label on as many lines as it needs.
	</p>
</div>
