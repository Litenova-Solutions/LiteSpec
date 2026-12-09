<script lang="ts">
	import ConfirmDialog from '#blocks/ConfirmDialog.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let open = $state(false);
	let error = $state<string | null>(null);
	let status = $state('');
	let deletingName = $state<string | null>(null);
	let items = $state<string[]>(['Quarterly report', 'Team offsite plan']);

	async function handleConfirm(): Promise<void> {
		await new Promise((resolve) => setTimeout(resolve, 600));
		if (stress) {
			error = 'This item is still referenced by other records and cannot be deleted yet.';
			throw new Error('Refused');
		}
		error = null;
		if (deletingName !== null) {
			const name = deletingName;
			items = items.filter((item) => item !== name);
			status = `Deleted ${name}.`;
			deletingName = null;
		}
	}

	function askDelete(name: string): void {
		deletingName = name;
		error = null;
		status = '';
		open = true;
	}
</script>

<div class="space-y-3">
	<p class="text-sm text-muted-foreground">
		{stress
			? 'Open the dialog and confirm. The confirmation is refused, so the refusal message stays visible in the dialog.'
			: 'Open the dialog for an item and confirm. A confirmed deletion removes the item from this list.'}
	</p>

	{#if status !== ''}
		<p class="text-sm" aria-live="polite">{status}</p>
	{/if}

	{#if items.length === 0}
		<p class="text-sm text-muted-foreground">No items left to delete in this demo.</p>
	{:else}
		<ul class="space-y-2">
			{#each items as item (item)}
				<li class="flex items-center gap-3">
					<span class="text-sm">{item}</span>
					<Button variant="destructive" size="sm" onclick={() => askDelete(item)}>Delete item</Button>
				</li>
			{/each}
		</ul>
	{/if}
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
