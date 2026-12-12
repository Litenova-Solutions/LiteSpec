<script lang="ts" module>
	export interface CommandPaletteItem {
		id: string;
		label: string;
		group?: string;
		keywords?: string;
		shortcut?: readonly string[];
		href?: string;
		disabled?: boolean;
		badge?: string;
		onSelect?: () => void;
	}
</script>

<script lang="ts">
	import { Badge } from '#lib/components/ui/badge/index.js';
	import * as Command from '#lib/components/ui/command/index.js';
	import { Kbd, KbdGroup } from '#lib/components/ui/kbd/index.js';
	import { SvelteMap, SvelteSet } from 'svelte/reactivity';
	import { isBrowserReservedShortcut, isPaletteToggle } from './overlay-helpers.js';
	import { cn } from '#lib/utils.js';

	let {
		open = $bindable(false),
		items,
		recentIds = undefined,
		recentGroupLabel = 'Recent',
		defaultGroupLabel = 'Commands',
		title = 'Command palette',
		description = 'Search pages and actions',
		searchPlaceholder = 'Type a command or search...',
		emptyText = 'No matching commands.',
		onSelect = undefined,
		class: className = undefined
	}: {
		open?: boolean;
		items: readonly CommandPaletteItem[];
		recentIds?: readonly string[];
		recentGroupLabel?: string;
		defaultGroupLabel?: string;
		title?: string;
		description?: string;
		searchPlaceholder?: string;
		emptyText?: string;
		onSelect?: (item: CommandPaletteItem) => void;
		class?: string;
	} = $props();

	interface PaletteEntry {
		item: CommandPaletteItem;
		shortcut: string[];
	}

	interface PaletteGroup {
		label: string;
		value: string;
		entries: PaletteEntry[];
	}

	const isMac =
		typeof navigator !== 'undefined' && /Mac|iPhone|iPad/.test(navigator.platform ?? '');

	function shortcutLabels(shortcut: readonly string[] | undefined): string[] {
		if (shortcut === undefined || isBrowserReservedShortcut(shortcut)) {
			return [];
		}
		return shortcut
			.map((token) => token.trim())
			.filter((token) => token !== '')
			.map((token) => (token.toLowerCase() === 'mod' ? (isMac ? 'Cmd' : 'Ctrl') : token));
	}

	const grouped = $derived.by((): PaletteGroup[] => {
		const byId = new SvelteMap(items.map((item) => [item.id, item] as const));
		const recentEntries: PaletteEntry[] = [];
		const seenRecent = new SvelteSet<string>();
		for (const id of recentIds ?? []) {
			const item = byId.get(id);
			if (item !== undefined && !seenRecent.has(id)) {
				seenRecent.add(id);
				recentEntries.push({ item, shortcut: shortcutLabels(item.shortcut) });
			}
		}

		const groups = new SvelteMap<string, PaletteEntry[]>();
		for (const item of items) {
			if (seenRecent.has(item.id)) continue;
			const label =
				item.group !== undefined && item.group.trim() !== '' ? item.group : defaultGroupLabel;
			const entries = groups.get(label) ?? [];
			entries.push({ item, shortcut: shortcutLabels(item.shortcut) });
			groups.set(label, entries);
		}

		const result: PaletteGroup[] = [];
		if (recentEntries.length > 0) {
			result.push({ label: recentGroupLabel, value: 'recent', entries: recentEntries });
		}
		for (const [label, entries] of groups) {
			result.push({ label, value: `group:${label}`, entries });
		}
		return result;
	});

	function handleWindowKeydown(event: KeyboardEvent): void {
		if (!isPaletteToggle(event)) {
			return;
		}
		event.preventDefault();
		open = !open;
	}

	function handleSelect(item: CommandPaletteItem): void {
		open = false;
		item.onSelect?.();
		onSelect?.(item);
		if (item.href !== undefined && item.onSelect === undefined && onSelect === undefined) {
			if (typeof window !== 'undefined') {
				window.location.assign(item.href);
			}
		}
	}
</script>

<svelte:window onkeydown={handleWindowKeydown} />

<Command.Dialog
	bind:open
	{title}
	{description}
	class={cn('sm:max-w-lg', className)}
>
	<Command.Input placeholder={searchPlaceholder} />
	<Command.List>
		<Command.Empty>{emptyText}</Command.Empty>
		{#each grouped as group (group.value)}
			<Command.Group heading={group.label} value={group.value}>
				{#each group.entries as entry (`${group.value}:${entry.item.id}`)}
					<Command.Item
						value={`${group.value}:${entry.item.id}`}
						keywords={[
							entry.item.label,
							entry.item.id,
							entry.item.keywords ?? '',
							entry.item.group ?? ''
						]}
						disabled={entry.item.disabled}
						onSelect={() => handleSelect(entry.item)}
					>
						<span class="min-w-0 flex-1 truncate" title={entry.item.label}>
							{entry.item.label}
						</span>
						{#if entry.item.badge !== undefined}
							<Badge variant="secondary" class="shrink-0">{entry.item.badge}</Badge>
						{/if}
						{#if entry.shortcut.length > 0}
							<Command.Shortcut>
								<span class="sr-only">Shortcut: {entry.shortcut.join(' ')}</span>
								<KbdGroup aria-hidden="true">
									{#each entry.shortcut as key, index (key + index)}
										{#if index > 0}
											<span class="text-muted-foreground text-xs">+</span>
										{/if}
										<Kbd>{key}</Kbd>
									{/each}
								</KbdGroup>
							</Command.Shortcut>
						{/if}
					</Command.Item>
				{/each}
			</Command.Group>
		{/each}
	</Command.List>
</Command.Dialog>
