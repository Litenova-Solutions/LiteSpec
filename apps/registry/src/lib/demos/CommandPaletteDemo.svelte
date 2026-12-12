<script lang="ts">
	import CommandPalette from '#blocks/CommandPalette.svelte';
	import type { CommandPaletteItem } from '#blocks/CommandPalette.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let open = $state(false);
	let emptyCatalog = $state(false);
	let status = $state('');

	const items: CommandPaletteItem[] = $derived.by(() => {
		if (emptyCatalog) {
			return [];
		}
		return stress
			? [
					{ id: 'new-item', label: 'Create a new item with a very long name', group: 'Actions', shortcut: ['mod', '.'] },
					{ id: 'open-reports', label: 'Open reports', group: 'Pages', shortcut: ['mod', '/'] },
					{ id: 'open-projects', label: 'Open projects', group: 'Pages' },
					{ id: 'open-team', label: 'Open team members', group: 'Pages', href: '#team' },
					{ id: 'search-documents', label: 'Search documents', group: 'Actions', shortcut: ['mod', 'shift', 'y'] },
					{ id: 'export-data', label: 'Export workspace data to a file', group: 'Actions', badge: 'New' },
					{ id: 'archive-project', label: 'Archive the selected project', group: 'Actions', disabled: true },
					{ id: 'open-settings', label: 'Open workspace settings', group: 'Administration', shortcut: ['mod', ','] },
					{ id: 'reload-reports', label: 'Reload reports', group: 'Administration', shortcut: ['mod', 'r'] },
					{ id: 'invite-member', label: 'Invite a team member by email address', group: 'Administration' }
				]
			: [
					{ id: 'new-item', label: 'Create a new item', group: 'Actions', shortcut: ['mod', '.'] },
					{ id: 'open-reports', label: 'Open reports', group: 'Pages', shortcut: ['mod', '/'] },
					{ id: 'open-projects', label: 'Open projects', group: 'Pages' },
					{ id: 'open-team', label: 'Open team members', group: 'Pages' },
					{ id: 'search-documents', label: 'Search documents', group: 'Actions', shortcut: ['mod', 'shift', 'y'] },
					{ id: 'open-settings', label: 'Open workspace settings', group: 'Administration', shortcut: ['mod', ','] }
				];
	});
</script>

<div class="space-y-3 p-4">
	<h2 class="text-lg font-semibold tracking-tight">Workspace</h2>
	<p class="max-w-prose text-sm text-muted-foreground">
		Press Ctrl+K (Cmd+K on a Mac) anywhere on the page to open the palette, or use the button. Choosing a
		command closes the palette and reports the selection here.
	</p>
	<div class="flex flex-wrap items-center gap-2">
		<Button onclick={() => (open = true)}>Open command palette</Button>
		<Button variant="outline" onclick={() => (emptyCatalog = !emptyCatalog)}>
			{emptyCatalog ? 'Restore commands' : 'Empty the catalog'}
		</Button>
	</div>
	{#if status !== ''}
		<p class="text-sm" aria-live="polite">{status}</p>
	{/if}
</div>

<CommandPalette
	bind:open
	{items}
	recentIds={stress ? ['export-data', 'missing-item'] : ['open-reports', 'new-item']}
	recentGroupLabel={stress ? 'Last used' : 'Recent'}
	defaultGroupLabel={stress ? 'Other commands' : 'Commands'}
	title={stress ? 'Workspace command palette' : 'Command palette'}
	description={stress ? 'Search pages, records and actions across the workspace' : 'Search pages and actions'}
	searchPlaceholder={stress ? 'Search pages, records and actions...' : 'Type a command or search...'}
	emptyText={stress ? 'Nothing matches that search. Try a shorter word.' : 'No matching commands.'}
	onSelect={(item) => (status = `Selected: ${item.label}.`)}
/>
