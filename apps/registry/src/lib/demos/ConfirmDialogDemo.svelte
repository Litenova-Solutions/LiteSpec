<script lang="ts">
	import ConfirmDialog from '#blocks/ConfirmDialog.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { untrack } from 'svelte';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let open = $state(untrack(() => stress));
	let error = $state<string | null>(null);

	async function handleConfirm(): Promise<void> {
		await new Promise((resolve) => setTimeout(resolve, 500));
		if (stress) {
			error = 'This item is still referenced by other records and cannot be deleted yet.';
			throw new Error('Refused');
		}
		error = null;
	}
</script>

<div class="space-y-3">
	<p class="text-sm text-muted-foreground">
		{stress
			? 'Stress mode opens the dialog and the confirmation is refused, so the refusal message stays visible.'
			: 'Open the dialog and confirm. The dialog closes when the confirmation resolves.'}
	</p>
	<Button variant="destructive" onclick={() => { error = null; open = true; }}>Delete item</Button>
</div>

<ConfirmDialog
	bind:open
	title="Delete this item?"
	description="This permanently deletes the item and its history. This action cannot be undone."
	confirmLabel="Delete item"
	variant="destructive"
	{error}
	onConfirm={handleConfirm}
/>
