<script lang="ts">
	import UnderlineTabs from '#blocks/UnderlineTabs.svelte';
	import type { UnderlineTabItem } from '#blocks/UnderlineTabs.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let value = $state('overview');

	const items: UnderlineTabItem[] = $derived(
		stress
			? [
					{ id: 'overview', label: 'Overview of the complete workspace', countText: formatCountText(locale, 128) },
					{ id: 'activity', label: 'Recent activity', countText: formatCountText(locale, 42) },
					{ id: 'members', label: 'Team members', countText: formatCountText(locale, 58) },
					{ id: 'archived', label: 'Archived items', countText: formatCountText(locale, 7), disabled: true }
				]
			: [
					{ id: 'overview', label: 'Overview', countText: formatCountText(locale, 24) },
					{ id: 'activity', label: 'Activity', countText: formatCountText(locale, 9) },
					{ id: 'members', label: 'Members', countText: formatCountText(locale, 12) }
				]
	);

	const panels: Record<string, string> = {
		overview: 'Progress and recent activity for this project, with the latest summary at the top.',
		activity: 'Every change in this workspace, newest first, including comments and approvals.',
		members: 'People with access to this workspace and the role each person holds.',
		archived: 'Archived items are read-only.'
	};
</script>

<div class="space-y-4">
	<UnderlineTabs bind:value {items} ariaLabel="Project sections" />
	<p class="text-sm text-muted-foreground" aria-live="polite">
		<span class="font-medium text-foreground">{items.find((item) => item.id === value)?.label ?? value}.</span>
		{panels[value] ?? ''}
	</p>
	<p class="text-xs text-muted-foreground">Use the arrow keys to move between tabs.</p>
</div>
