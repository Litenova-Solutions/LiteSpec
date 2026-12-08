<script lang="ts">
	import ActiveFilterChips from '#blocks/ActiveFilterChips.svelte';
	import type { ActiveFilterChip } from '#blocks/ActiveFilterChips.svelte';
	import FacetPopover from '#blocks/FacetPopover.svelte';
	import PaginationBar from '#blocks/PaginationBar.svelte';
	import RangePopover from '#blocks/RangePopover.svelte';
	import { formatCountText } from '#lib/catalog.js';
	import type { FacetOption } from '#blocks/table-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	let selected = $state<string[]>(['open']);
	let rangeMin = $state('');
	let rangeMax = $state('');
	let pageIndex = $state(0);
	let pageSize = $state(10);

	const facetOptions: FacetOption[] = $derived(
		stress
			? [
					{ value: 'open', label: 'Open items waiting for a first response', count: 128 },
					{ value: 'pending', label: 'Pending review', count: 42 },
					{ value: 'approved', label: 'Approved', count: 310 },
					{ value: 'rejected', label: 'Rejected', count: 17 },
					{ value: 'archived', label: 'Archived', count: 96 }
				]
			: [
					{ value: 'open', label: 'Open', count: 24 },
					{ value: 'pending', label: 'Pending review', count: 9 },
					{ value: 'approved', label: 'Approved', count: 310 }
				]
	);

	const chips: ActiveFilterChip[] = $derived([
		...selected.map((value) => ({
			id: `facet-${value}`,
			label: 'Status',
			value: facetOptions.find((option) => option.value === value)?.label ?? value,
			onRemove: () => (selected = selected.filter((entry) => entry !== value))
		})),
		...(rangeMin !== '' || rangeMax !== ''
			? [
					{
						id: 'range-amount',
						label: 'Amount',
						value: `${rangeMin || '0'} to ${rangeMax || 'any'}`,
						onRemove: () => {
							rangeMin = '';
							rangeMax = '';
						}
					}
				]
			: [])
	]);

	function resetAll(): void {
		selected = [];
		rangeMin = '';
		rangeMax = '';
	}
</script>

<div class="space-y-4">
	<div class="flex flex-wrap items-center gap-2">
		<FacetPopover
			title="Status"
			options={facetOptions}
			bind:selected
			searchPlaceholder="Search statuses"
		/>
		<RangePopover
			title="Amount"
			bind:min={rangeMin}
			bind:max={rangeMax}
			presets={[
				{ label: 'Under 100', max: 100 },
				{ label: '100 to 1,000', min: 100, max: 1000 },
				{ label: 'Over 1,000', min: 1000 }
			]}
		/>
		<p class="text-sm text-muted-foreground">{formatCountText(locale, 128)} items</p>
	</div>

	<ActiveFilterChips {chips} onResetAll={resetAll} />

	<PaginationBar
		{pageIndex}
		{pageSize}
		totalCount={128}
		onPageChange={(next) => (pageIndex = next)}
		onPageSizeChange={(next) => {
			pageSize = next;
			pageIndex = 0;
		}}
	/>
</div>
