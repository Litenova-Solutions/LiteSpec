<script lang="ts">
	import FilterBar from '#blocks/FilterBar.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import * as Select from '#lib/components/ui/select/index.js';
	import { formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoItem {
		id: string;
		name: string;
		status: 'active' | 'done';
		category: string;
		owner: 'mine' | 'team';
	}

	const baseNames = [
		'Quarterly report',
		'Team offsite plan',
		'Software licences',
		'Office supplies order',
		'Travel to client site',
		'Website maintenance',
		'Conference tickets',
		'Hardware replacement',
		'Training course',
		'Courier delivery',
		'Venue hire',
		'Printed materials',
		'Budget forecast',
		'Hiring plan',
		'Contract draft',
		'Monthly summary',
		'Project kickoff notes',
		'Design review',
		'Sales pipeline update',
		'Support rota',
		'Invoice batch',
		'Product roadmap',
		'Security review',
		'Year-end checklist'
	];
	const categories = ['reports', 'events', 'services'];

	// In stress mode the same names repeat with a round suffix, giving 128
	// items: 42 active and 86 completed. Normal mode has 24 items: 9 active
	// and 15 completed. Tab counts are computed from this dataset, so the
	// result count below always matches the tabs.
	const dataset = $derived.by<DemoItem[]>(() => {
		const total = stress ? 128 : 24;
		const activeCount = stress ? 42 : 9;
		return Array.from({ length: total }, (_, index) => {
			const round = Math.floor(index / baseNames.length);
			const base = baseNames[index % baseNames.length] ?? 'Item';
			return {
				id: `item-${index + 1}`,
				name: round === 0 ? base : `${base} ${round + 1}`,
				status: index < activeCount ? ('active' as const) : ('done' as const),
				category: categories[index % categories.length] ?? 'reports',
				owner: index % 3 === 0 ? ('mine' as const) : ('team' as const)
			};
		});
	});

	let search = $state('');
	let activeTab = $state('all');
	let category = $state('reports');
	let owner = $state('everyone');
	let secondaryOpen = $state(false);
	let exportStatus = $state('');

	function matchesSearchAndFilters(item: DemoItem): boolean {
		const needle = search.trim().toLowerCase();
		if (needle !== '' && !item.name.toLowerCase().includes(needle)) return false;
		if (category !== 'reports' && item.category !== category) return false;
		if (owner === 'mine' && item.owner !== 'mine') return false;
		return true;
	}

	// Tab counts respect the search and the selects, but not the active tab.
	const tabBase = $derived(dataset.filter(matchesSearchAndFilters));
	const filtered = $derived(
		tabBase.filter((item) => activeTab === 'all' || item.status === activeTab)
	);

	const tabs = $derived([
		{
			value: 'all',
			label: stress ? 'All items in this workspace' : 'All',
			countText: formatCountText(locale, tabBase.length)
		},
		{
			value: 'active',
			label: 'Active',
			countText: formatCountText(locale, tabBase.filter((item) => item.status === 'active').length)
		},
		{
			value: 'done',
			label: stress ? 'Completed' : 'Done',
			countText: formatCountText(locale, tabBase.filter((item) => item.status === 'done').length)
		}
	]);

	const hasActiveFilters = $derived(
		search.trim() !== '' || activeTab !== 'all' || category !== 'reports' || owner !== 'everyone'
	);
	const resultCountText = $derived(`${formatCountText(locale, filtered.length)} items`);

	function resetFilters(): void {
		search = '';
		activeTab = 'all';
		category = 'reports';
		owner = 'everyone';
		secondaryOpen = false;
		exportStatus = '';
	}
</script>

<div class="space-y-2">
	<FilterBar
		bind:search
		bind:activeTab
		bind:secondaryOpen
		{tabs}
		{hasActiveFilters}
		{resultCountText}
		searchPlaceholder="Search items"
		onReset={resetFilters}
	>
		{#snippet filters()}
			<div class="flex items-center gap-2">
				<Label for="demo-filter-category">Category</Label>
				<Select.Root type="single" bind:value={category}>
					<Select.Trigger id="demo-filter-category" class="w-36">
						<Select.Value placeholder="Category" />
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="reports" label="Reports" />
						<Select.Item value="events" label="Events" />
						<Select.Item value="services" label="Services" />
					</Select.Content>
				</Select.Root>
			</div>
		{/snippet}

		{#snippet secondaryFilters()}
			<div class="flex items-center gap-2">
				<Label for="demo-filter-owner">Owner</Label>
				<Select.Root type="single" bind:value={owner}>
					<Select.Trigger id="demo-filter-owner" class="w-36">
						<Select.Value placeholder="Owner" />
					</Select.Trigger>
					<Select.Content>
						<Select.Item value="everyone" label="Everyone" />
						<Select.Item value="mine" label="Only mine" />
					</Select.Content>
				</Select.Root>
			</div>
		{/snippet}

		{#snippet trailing()}
			<Button
				variant="outline"
				size="sm"
				onclick={() =>
					(exportStatus = `Exported ${resultCountText} as CSV in this demo.`)}
			>
				Export
			</Button>
		{/snippet}
	</FilterBar>

	<p class="text-sm text-muted-foreground" aria-live="polite">
		Secondary filters: {secondaryOpen ? 'open' : 'closed'}.
	</p>

	{#if exportStatus !== ''}
		<p class="text-sm text-muted-foreground" aria-live="polite">{exportStatus}</p>
	{/if}
</div>
