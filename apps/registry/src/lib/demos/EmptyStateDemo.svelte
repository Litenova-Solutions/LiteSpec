<script lang="ts">
	import EmptyState from '#blocks/EmptyState.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import FolderPlusIcon from '@lucide/svelte/icons/folder-plus';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let status = $state('');
	let createdCount = $state(0);
</script>

<div class="space-y-4">
	<EmptyState
		title={stress ? 'No projects in this workspace yet, and none are archived either' : 'No projects yet'}
		description={stress
			? 'Projects you create will appear here with their progress, owners, and latest activity. Nothing has been archived in this workspace.'
			: 'Projects you create will appear here with their progress and latest activity.'}
	>
		{#snippet actions()}
			<Button
				size="sm"
				onclick={() => {
					createdCount += 1;
					status = `Project creation started ${createdCount} time${createdCount === 1 ? '' : 's'} in this demo.`;
				}}
			>
				Create a project
			</Button>
			<Button size="sm" variant="outline" onclick={() => (status = 'Import options are not part of this preview.')}>
				Import instead
			</Button>
		{/snippet}
	</EmptyState>

	{#if status !== ''}
		<p class="text-sm text-muted-foreground" aria-live="polite">{status}</p>
	{/if}

	<EmptyState
		kind="no-results"
		title={stress ? 'No projects match the current search and filters in this workspace' : 'No matching projects'}
		description={stress
			? 'Change the search terms or clear one of the filters to bring projects back into the list.'
			: 'Change the search or clear a filter to see more projects.'}
	/>

	<EmptyState
		title="No archived items"
		description="Items you archive will appear here."
		density="compact"
		bordered={false}
	/>

	<EmptyState title="Nothing to show yet" density="page">
		{#snippet icon()}
			<FolderPlusIcon aria-hidden="true" />
		{/snippet}
		{#snippet actions()}
			<Button size="sm" variant="outline">Add a folder</Button>
		{/snippet}
	</EmptyState>
</div>
