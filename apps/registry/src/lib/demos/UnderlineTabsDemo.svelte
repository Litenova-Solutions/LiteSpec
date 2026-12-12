<script lang="ts">
	import UnderlineTabs from '#blocks/UnderlineTabs.svelte';
	import type { UnderlineTabItem } from '#blocks/UnderlineTabs.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let value = $state('overview');
	let navValue = $state('overview');
	let changes = $state(0);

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
					{ id: 'activity', label: 'Activity', count: 9 },
					{ id: 'members', label: 'Members', countText: formatCountText(locale, 12) },
					{ id: 'archived', label: 'Archived', disabled: true }
				]
	);

	const navItems: UnderlineTabItem[] = $derived(
		stress
			? [
					{ id: 'overview', label: 'Overview of the complete workspace', href: '#demo-nav-overview', countText: formatCountText(locale, 128) },
					{ id: 'activity', label: 'Recent activity', href: '#demo-nav-activity', countText: formatCountText(locale, 42) },
					{ id: 'members', label: 'Team members', href: '#demo-nav-members', countText: formatCountText(locale, 58) },
					{ id: 'archived', label: 'Archived items', href: '#demo-nav-archived', disabled: true }
				]
			: [
					{ id: 'overview', label: 'Overview', href: '#demo-nav-overview' },
					{ id: 'activity', label: 'Activity', href: '#demo-nav-activity', count: 9 },
					{ id: 'members', label: 'Members', href: '#demo-nav-members', countText: formatCountText(locale, 12) }
				]
	);

	const panels: Record<string, string> = {
		overview: 'Progress and recent activity for this project, with the latest summary at the top.',
		activity: 'Every change in this workspace, newest first, including comments and approvals.',
		members: 'People with access to this workspace and the role each person holds.',
		archived: 'Archived items are read-only.'
	};
</script>

<div class="space-y-6">
	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Tabs mode</h3>
		<UnderlineTabs
			bind:value
			{items}
			ariaLabel="Project sections"
			onValueChange={() => (changes += 1)}
		/>
		<p class="text-sm text-muted-foreground" aria-live="polite">
			<span class="font-medium text-foreground">{items.find((item) => item.id === value)?.label ?? value}.</span>
			{panels[value] ?? ''}
		</p>
		<p class="text-xs text-muted-foreground">Selection changes: {changes}</p>
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">Navigation mode</h3>
		<UnderlineTabs
			mode="navigation"
			bind:value={navValue}
			items={navItems}
			ariaLabel="Workspace sections"
		/>
		<div class="space-y-1 text-sm">
			<p id="demo-nav-overview" class="scroll-mt-4 text-muted-foreground">Overview content is shown at this address.</p>
			<p id="demo-nav-activity" class="scroll-mt-4 text-muted-foreground">Recent activity content is shown at this address.</p>
			<p id="demo-nav-members" class="scroll-mt-4 text-muted-foreground">Team member content is shown at this address.</p>
			<p id="demo-nav-archived" class="scroll-mt-4 text-muted-foreground">Archived content is shown at this address.</p>
		</div>
	</section>

	<section class="space-y-3">
		<h3 class="text-sm font-semibold">No items</h3>
		<UnderlineTabs items={[]} ariaLabel="Empty sections" />
		<p class="text-sm text-muted-foreground">With no items, the row draws nothing.</p>
	</section>
</div>
