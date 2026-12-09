<script lang="ts">
	import CommandPalette from '#blocks/CommandPalette.svelte';
	import type { CommandPaletteItem } from '#blocks/CommandPalette.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import type { DemoProps } from './types.js';

	let { stress = false }: DemoProps = $props();

	let open = $state(false);
	let status = $state('');

	const items: CommandPaletteItem[] = $derived(
		stress
			? [
					{ id: 'new-item', label: 'Create a new item with a very long name', group: 'Actions', shortcut: ['mod', 'n'] },
					{ id: 'open-reports', label: 'Open reports', group: 'Pages', shortcut: ['mod', 'r'] },
					{ id: 'open-projects', label: 'Open projects', group: 'Pages' },
					{ id: 'open-team', label: 'Open team members', group: 'Pages' },
					{ id: 'search-documents', label: 'Search documents', group: 'Actions', shortcut: ['mod', 'shift', 'f'] },
					{ id: 'export-data', label: 'Export workspace data to a file', group: 'Actions', badge: 'New' },
					{ id: 'archive-project', label: 'Archive the selected project', group: 'Actions', disabled: true },
					{ id: 'open-settings', label: 'Open workspace settings', group: 'Administration', shortcut: ['mod', ','] },
					{ id: 'invite-member', label: 'Invite a team member by email address', group: 'Administration' }
				]
			: [
					{ id: 'new-item', label: 'Create a new item', group: 'Actions', shortcut: ['mod', 'n'] },
					{ id: 'open-reports', label: 'Open reports', group: 'Pages', shortcut: ['mod', 'r'] },
					{ id: 'open-projects', label: 'Open projects', group: 'Pages' },
					{ id: 'open-team', label: 'Open team members', group: 'Pages' },
					{ id: 'search-documents', label: 'Search documents', group: 'Actions', shortcut: ['mod', 'shift', 'f'] },
					{ id: 'open-settings', label: 'Open workspace settings', group: 'Administration', shortcut: ['mod', ','] }
				]
	);
</script>

<div class="space-y-3 p-4">
	<h2 class="text-lg font-semibold tracking-tight">Workspace</h2>
	<p class="max-w-prose text-sm text-muted-foreground">
		Open the palette and search pages and actions. Choosing a command closes the palette and reports the
		selection here.
	</p>
	<Button onclick={() => (open = true)}>Open command palette</Button>
	<p class="text-xs text-muted-foreground">Shortcut hint: Mod+K</p>
	{#if status !== ''}
		<p class="text-sm" aria-live="polite">{status}</p>
	{/if}
</div>

<CommandPalette
	bind:open
	{items}
	recentIds={['open-reports', 'new-item']}
	onSelect={(item) => (status = `Selected: ${item.label}.`)}
/>
