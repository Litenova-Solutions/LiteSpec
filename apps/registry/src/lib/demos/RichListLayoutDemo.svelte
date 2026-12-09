<script lang="ts">
	import RichListLayout from '#blocks/RichListLayout.svelte';
	import DetailDrawer from '#blocks/DetailDrawer.svelte';
	import UnderlineTabs from '#blocks/UnderlineTabs.svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Input } from '#lib/components/ui/input/index.js';
	import { Label } from '#lib/components/ui/label/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoRow {
		id: string;
		name: string;
		detail: string;
		amount: number;
		status: 'active' | 'done';
	}

	const allRows: DemoRow[] = $derived.by(() => {
		const base = [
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
			'Printed materials'
		];
		const total = stress ? 20 : 12;
		return Array.from({ length: total }, (_, index) => {
			const round = Math.floor(index / base.length);
			const name = base[index % base.length] ?? 'Item';
			return {
				id: `row-${index + 1}`,
				name: stress && round > 0 ? `${name} ${round + 1}` : name,
				detail: stress ? 'Finance, updated this week with a longer note' : 'Finance',
				amount: 120 + ((index * 173) % 2100),
				status: index % 3 === 2 ? ('done' as const) : ('active' as const)
			};
		});
	});

	let search = $state('');
	let activeTab = $state('all');
	let pageIndex = $state(0);
	const pageSize = 5;

	let selected = $state<DemoRow | null>(null);
	let drawerOpen = $state(false);
	let frameWidth = $state<'default' | 'narrow' | 'wide'>('default');
	let metricsDensityState = $state<'kpi' | 'meta'>('meta');
	let status = $state('');

	const widthOptions: { value: 'default' | 'narrow' | 'wide'; label: string }[] = [
		{ value: 'default', label: 'Default width' },
		{ value: 'narrow', label: 'Narrow width' },
		{ value: 'wide', label: 'Wide width' }
	];

	const densityOptions: { value: 'kpi' | 'meta'; label: string }[] = [
		{ value: 'kpi', label: 'KPI density' },
		{ value: 'meta', label: 'Meta density' }
	];

	function toggleClass(active: boolean): string {
		return [
			'inline-flex h-8 items-center rounded-md border px-2.5 text-xs font-medium',
			active
				? 'border-border bg-secondary text-secondary-foreground'
				: 'border-input bg-background text-muted-foreground hover:text-foreground'
		].join(' ');
	}

	const filtered = $derived(
		allRows.filter((row) => {
			const needle = search.trim().toLowerCase();
			if (needle !== '' && !`${row.name} ${row.detail}`.toLowerCase().includes(needle)) return false;
			if (activeTab !== 'all' && row.status !== activeTab) return false;
			return true;
		})
	);

	const pageCount = $derived(Math.max(1, Math.ceil(filtered.length / pageSize)));
	const effectivePage = $derived(Math.min(pageIndex, pageCount - 1));
	const pageRows = $derived(filtered.slice(effectivePage * pageSize, effectivePage * pageSize + pageSize));
	const totalAmount = $derived(filtered.reduce((sum, row) => sum + row.amount, 0));

	const metricsItems = $derived([
		{
			id: 'total',
			label: 'Items in this list',
			value: formatCountText(locale, allRows.length),
			badge: { label: 'Live', tone: 'info' as const }
		},
		{ id: 'shown', label: 'Matching the filters', value: formatCountText(locale, filtered.length) },
		{
			id: 'amount',
			label: 'Matching amount',
			value: formatAmountText(locale, totalAmount),
			mono: true
		}
	]);

	function openRow(row: DemoRow): void {
		selected = row;
		drawerOpen = true;
	}
</script>

<RichListLayout
	title={stress ? 'Workspace items for the complete reporting period' : 'Workspace items'}
	description="A rich list page: metrics, tabs, a search toolbar, the list, pagination, and a detail drawer."
	metricsItems={metricsItems}
	metricsDensity={metricsDensityState}
	width={frameWidth}
	pagination={{
		pageIndex: effectivePage,
		pageSize,
		totalCount: filtered.length,
		pageSizeOptions: [5],
		onPageChange: (next) => (pageIndex = next)
	}}
>
	{#snippet tabs()}
		<UnderlineTabs
			bind:value={activeTab}
			ariaLabel="Filter by status"
			items={[
				{ id: 'all', label: 'All items', countText: formatCountText(locale, allRows.length) },
				{
					id: 'active',
					label: 'Active',
					countText: formatCountText(locale, allRows.filter((row) => row.status === 'active').length)
				},
				{
					id: 'done',
					label: 'Done',
					countText: formatCountText(locale, allRows.filter((row) => row.status === 'done').length)
				}
			]}
			onValueChange={() => (pageIndex = 0)}
		/>
	{/snippet}

	{#snippet toolbar()}
		<div class="flex flex-wrap items-end gap-2">
			<div class="space-y-1.5">
				<Label for="demo-rich-search">Search items</Label>
				<Input
					id="demo-rich-search"
					type="search"
					placeholder="Search by name"
					bind:value={search}
					oninput={() => (pageIndex = 0)}
				/>
			</div>
			<p class="pb-2 text-sm text-muted-foreground" aria-live="polite">
				{formatCountText(locale, filtered.length)} items match.
			</p>
			<span class="flex flex-wrap items-center gap-2" role="group" aria-label="List width">
				{#each widthOptions as option (option.value)}
					<button
						type="button"
						aria-pressed={frameWidth === option.value}
						class={toggleClass(frameWidth === option.value)}
						onclick={() => (frameWidth = option.value)}
					>
						{option.label}
					</button>
				{/each}
			</span>
			<span class="flex flex-wrap items-center gap-2" role="group" aria-label="Metrics density">
				{#each densityOptions as option (option.value)}
					<button
						type="button"
						aria-pressed={metricsDensityState === option.value}
						class={toggleClass(metricsDensityState === option.value)}
						onclick={() => (metricsDensityState = option.value)}
					>
						{option.label}
					</button>
				{/each}
			</span>
		</div>
	{/snippet}

	{#if pageRows.length === 0}
		<p class="rounded-lg border border-dashed p-6 text-center text-sm text-muted-foreground">
			No items match the current search and tab.
		</p>
	{:else}
		<ul class="divide-y rounded-lg border">
			{#each pageRows as row (row.id)}
				<li>
					<button
						type="button"
						class="flex w-full items-center justify-between gap-3 px-3 py-2.5 text-left hover:bg-muted"
						onclick={() => openRow(row)}
					>
						<span class="min-w-0">
							<span class="block truncate text-sm font-medium">{row.name}</span>
							<span class="block text-xs text-muted-foreground">{row.detail}</span>
						</span>
						<span class="flex shrink-0 items-center gap-3">
							<span class="text-xs text-muted-foreground">{row.status === 'active' ? 'Active' : 'Done'}</span>
							<span class="text-sm tabular-nums">{formatAmountText(locale, row.amount)}</span>
						</span>
					</button>
				</li>
			{/each}
		</ul>
	{/if}

	{#snippet footer()}
		<p class="text-sm text-muted-foreground">
			Matching total: <span class="font-medium text-foreground">{formatAmountText(locale, totalAmount)}</span>
		</p>
	{/snippet}

	{#snippet detailDrawer()}
		<DetailDrawer
			bind:open={drawerOpen}
			title={selected?.name ?? 'Details'}
			description={selected === null ? undefined : selected.detail}
			status={selected === null
				? undefined
				: { label: selected.status === 'active' ? 'Active' : 'Done', tone: selected.status === 'active' ? 'info' : 'positive' }}
			size="md"
		>
			{#if selected !== null}
				<dl class="space-y-3">
					<div class="flex items-baseline justify-between gap-4">
						<dt class="text-sm text-muted-foreground">Amount</dt>
						<dd class="text-sm font-medium tabular-nums">{formatAmountText(locale, selected.amount)}</dd>
					</div>
					<div class="flex items-baseline justify-between gap-4">
						<dt class="text-sm text-muted-foreground">Status</dt>
						<dd class="text-sm font-medium">{selected.status === 'active' ? 'Active' : 'Done'}</dd>
					</div>
				</dl>
			{/if}
			{#snippet footer()}
				<div class="flex flex-wrap items-center gap-2">
					<Button
						size="sm"
						onclick={() => {
							status = `Approved ${selected?.name ?? 'item'}.`;
							drawerOpen = false;
						}}
					>
						Approve
					</Button>
					<Button size="sm" variant="outline" onclick={() => (drawerOpen = false)}>Close</Button>
				</div>
			{/snippet}
		</DetailDrawer>
	{/snippet}
</RichListLayout>

{#if status !== ''}
	<p class="mt-3 text-sm" aria-live="polite">{status}</p>
{/if}
