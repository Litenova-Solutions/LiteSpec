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
			truncateLabel={true}
		/>
	</div>
	<p class="text-sm text-muted-foreground">
		The caution badge truncates its long label inside a narrow container and keeps the full text in its title.
	</p>
</div>
