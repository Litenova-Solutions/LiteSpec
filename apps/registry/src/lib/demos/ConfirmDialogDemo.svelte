<script lang="ts">
	import ConfirmDialog from '#blocks/ConfirmDialog.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	type Action = 'delete' | 'archive' | 'workspace';

	let open = $state(false);
	let action = $state<Action>('delete');
	let target = $state('');
	let error = $state<string | null>(null);
	let status = $state('');
	let items = $state<string[]>(['Quarterly report', 'Team offsite plan']);
	let workspaceDeleted = $state(false);

	const copy = $derived(
		action === 'workspace'
			? {
					title: 'Delete this workspace?',
					description:
						'This permanently deletes the workspace and every record in it. This action cannot be undone.',
					confirmLabel: 'Delete workspace',
					variant: 'destructive' as const,
					confirmName: 'Registry workspace'
				}
			: action === 'archive'
				? {
						title: `Archive ${target}?`,
						description: 'The item moves to the archive. You can restore it from there.',
						confirmLabel: 'Archive item',
						variant: 'default' as const,
						confirmName: undefined
					}
				: {
						title: 'Delete this item?',
						description:
							'This permanently deletes the item and its history. This action cannot be undone.',
						confirmLabel: 'Delete item',
						variant: 'destructive' as const,
						confirmName: undefined
					}
	);

	async function handleConfirm(): Promise<void> {
		await new Promise((resolve) => setTimeout(resolve, 600));
		if (stress) {
			error = 'This item is still referenced by other records and cannot be deleted yet.';
			throw new Error('Refused');
		}
		error = null;
		if (action === 'workspace') {
			workspaceDeleted = true;
			status = 'Deleted Registry workspace.';
		} else if (action === 'archive') {
			items = items.filter((item) => item !== target);
			status = `Archived ${target}.`;
		} else {
			items = items.filter((item) => item !== target);
			status = `Deleted ${target}.`;
		}
		target = '';
	}

	function ask(next: Action, name = ''): void {
		action = next;
		target = name;
		error = null;
		status = '';
		open = true;
	}
</script>

<div class="space-y-3">
	<p class="text-sm text-muted-foreground">
		{stress
			? 'Open a confirmation and confirm. The deletion is refused, so the refusal message stays visible in the dialog.'
			: 'Delete closes only through Cancel or Escape. Archive is not destructive, so an outside click closes it.'}
	</p>

	{#if status !== ''}
		<p class="text-sm" aria-live="polite">{status}</p>
	{/if}

	{#if items.length === 0}
		<p class="text-sm text-muted-foreground">No items left to delete in this demo.</p>
	{:else}
		<ul class="space-y-2">
			{#each items as item (item)}
				<li class="flex flex-wrap items-center gap-3">
					<span class="text-sm">{item}</span>
					<Button variant="outline" size="sm" onclick={() => ask('archive', item)}>Archive item</Button>
					<Button variant="destructive" size="sm" onclick={() => ask('delete', item)}>Delete item</Button>
				</li>
			{/each}
		</ul>
	{/if}

	{#if !workspaceDeleted}
		<Button variant="destructive" size="sm" onclick={() => ask('workspace')}>Delete workspace</Button>
	{/if}
</div>

<ConfirmDialog
	bind:open
	title={copy.title}
	description={copy.description}
	confirmLabel={copy.confirmLabel}
	confirmName={copy.confirmName}
	variant={copy.variant}
	{error}
	onConfirm={handleConfirm}
>
	{#if action === 'delete'}
		<ul class="list-disc space-y-1 ps-5 text-sm">
			<li>Weekly summary</li>
			<li>Budget sheet</li>
		</ul>
	{/if}
</ConfirmDialog>
