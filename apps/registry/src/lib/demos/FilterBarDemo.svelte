<script lang="ts">
	import FilterBar from '#blocks/FilterBar.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let search = $state('');
	let activeTab = $state('all');
	let category = $state('reports');

	const tabs = $derived(
		stress
			? [
					{ value: 'all', label: 'All items in this workspace', countText: formatCountText(locale, 128) },
					{ value: 'active', label: 'Active', countText: formatCountText(locale, 42) },
					{ value: 'done', label: 'Completed', countText: formatCountText(locale, 86) }
				]
			: [
					{ value: 'all', label: 'All', countText: formatCountText(locale, 24) },
					{ value: 'active', label: 'Active', countText: formatCountText(locale, 9) },
					{ value: 'done', label: 'Done', countText: formatCountText(locale, 15) }
				]
	);

	const hasActiveFilters = $derived(search.trim() !== '' || activeTab !== 'all' || category !== 'reports');
	const resultCountText = $derived(`${formatCountText(locale, 24)} items`);
</script>

<FilterBar
	bind:search
	bind:activeTab
	{tabs}
	{hasActiveFilters}
	{resultCountText}
	searchPlaceholder="Search items"
	onReset={() => {
		search = '';
		activeTab = 'all';
		category = 'reports';
	}}
>
	{#snippet filters()}
		<label class="flex items-center gap-2 text-sm">
			<span class="text-muted-foreground">Category</span>
			<select
				aria-label="Category"
				bind:value={category}
				class="h-9 rounded-md border border-input bg-background px-2 text-sm"
			>
				<option value="reports">Reports</option>
				<option value="events">Events</option>
				<option value="services">Services</option>
			</select>
		</label>
	{/snippet}

	{#snippet secondaryFilters()}
		<label class="flex items-center gap-2 text-sm">
			<span class="text-muted-foreground">Owner</span>
			<select aria-label="Owner" class="h-9 rounded-md border border-input bg-background px-2 text-sm">
				<option>Everyone</option>
				<option>Only mine</option>
			</select>
		</label>
	{/snippet}

	{#snippet trailing()}
		<Button variant="outline" size="sm">Export</Button>
	{/snippet}
</FilterBar>
