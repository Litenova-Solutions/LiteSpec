<script lang="ts">
	import DetailDrawer from '#blocks/DetailDrawer.svelte';
	import type { DetailDrawerSize } from '#blocks/overlay-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoItem {
		id: string;
		title: string;
		kind: string;
		owner: string;
		amount: number;
		statusLabel: string;
		statusTone: 'neutral' | 'positive' | 'caution' | 'destructive' | 'info';
		updated: string;
	}

	const items: DemoItem[] = $derived(
		stress
			? [
					{
						id: 'report',
						title: 'Quarterly report with a very long title that needs wrapping in the drawer heading',
						kind: 'Report',
						owner: 'Finance team',
						amount: 1240.5,
						statusLabel: 'Pending',
						statusTone: 'caution',
						updated: 'Jan 12, 2026'
					},
					{
						id: 'budget',
						title: 'Budget request for new equipment',
						kind: 'Request',
						owner: 'Operations',
						amount: 1899.99,
						statusLabel: 'Pending',
						statusTone: 'caution',
						updated: 'Jan 18, 2026'
					},
					{
						id: 'contract',
						title: 'Contract draft',
						kind: 'Document',
						owner: 'Legal',
						amount: 540,
						statusLabel: 'Waiting',
						statusTone: 'info',
						updated: 'Jan 20, 2026'
					},
					{
						id: 'summary',
						title: 'Monthly summary with supporting schedules and notes for the workspace owner',
						kind: 'Report',
						owner: 'Finance team',
						amount: 612.4,
						statusLabel: 'Approved',
						statusTone: 'positive',
						updated: 'Jan 25, 2026'
					}
				]
			: [
					{
						id: 'report',
						title: 'Quarterly report',
						kind: 'Report',
						owner: 'Finance team',
						amount: 1240.5,
						statusLabel: 'Pending',
						statusTone: 'caution',
						updated: 'Jan 12, 2026'
					},
					{
						id: 'budget',
						title: 'Budget request',
						kind: 'Request',
						owner: 'Operations',
						amount: 860,
						statusLabel: 'Pending',
						statusTone: 'caution',
						updated: 'Jan 18, 2026'
					},
					{
						id: 'contract',
						title: 'Contract draft',
						kind: 'Document',
						owner: 'Legal',
						amount: 432.99,
						statusLabel: 'Waiting',
						statusTone: 'info',
						updated: 'Jan 20, 2026'
					}
				]
	);

	const sizes: DetailDrawerSize[] = ['sm', 'md', 'lg'];

	function initialSize(): DetailDrawerSize {
		return stress ? 'lg' : 'md';
	}

	let size = $state<DetailDrawerSize>(initialSize());
	let selected = $state<DemoItem | null>(null);
	let open = $state(false);
	let status = $state('');

	function openItem(item: DemoItem): void {
		selected = item;
		open = true;
	}

	const detailRows = $derived(
		selected === null
			? []
			: [
					{ label: 'Kind', value: selected.kind },
					{ label: 'Owner', value: selected.owner },
					{ label: 'Amount', value: formatAmountText(locale, selected.amount) },
					{ label: 'Status', value: selected.statusLabel },
					{ label: 'Updated', value: selected.updated },
					...(stress
						? [
								{ label: 'Workspace', value: 'Registry workspace' },
								{ label: 'Reviewers', value: formatCountText(locale, 3) },
								{ label: 'Attachments', value: formatCountText(locale, 5) }
							]
						: [])
				]
	);
</script>

<div class="space-y-3">
	<p class="text-sm text-muted-foreground">
		Select an item to open its details in a drawer on the right. On a phone width the drawer fills the
		available width. The size sets the drawer width from the sm breakpoint up.
	</p>
	<div class="flex flex-wrap items-center gap-2" role="group" aria-label="Drawer size">
		{#each sizes as option (option)}
			<Button
				size="sm"
				variant={size === option ? 'default' : 'outline'}
				aria-pressed={size === option}
				onclick={() => (size = option)}
			>
				{option.toUpperCase()}
			</Button>
		{/each}
	</div>
	{#if status !== ''}
		<p class="text-sm" aria-live="polite">{status}</p>
	{/if}
	<ul class="space-y-2">
		{#each items as item (item.id)}
			<li>
				<button
					type="button"
					class="flex w-full items-center justify-between gap-3 rounded-lg border px-3 py-2 text-start hover:bg-muted"
					onclick={() => openItem(item)}
				>
					<span class="min-w-0">
						<span class="block truncate text-sm font-medium">{item.title}</span>
						<span class="block text-xs text-muted-foreground">{item.kind}, {item.owner}</span>
					</span>
					<span class="shrink-0 text-sm tabular-nums">{formatAmountText(locale, item.amount)}</span>
				</button>
			</li>
		{/each}
	</ul>
</div>

<DetailDrawer
	bind:open
	title={selected?.title ?? 'Details'}
	description={stress ? `${selected?.kind ?? ''} in the Registry workspace` : undefined}
	status={selected === null ? undefined : { label: selected.statusLabel, tone: selected.statusTone }}
	{size}
	detailHref={selected === null ? undefined : `#record-${selected.id}`}
	closeLabel={stress ? 'Dismiss details' : 'Close'}
	onOpenChange={(nextOpen) => {
		if (!nextOpen) status = 'Details closed.';
	}}
>
	{#snippet headerActions()}
		<Button size="sm" variant="ghost" onclick={() => (status = `Edit opened for ${selected?.title ?? 'item'}.`)}>
			Edit
		</Button>
	{/snippet}

	<dl class="space-y-3">
		{#each detailRows as row (row.label)}
			<div class="flex items-baseline justify-between gap-4">
				<dt class="text-sm text-muted-foreground">{row.label}</dt>
				<dd class="text-sm font-medium">{row.value}</dd>
			</div>
		{/each}
	</dl>
	<p class="mt-4 text-sm text-muted-foreground">
		The drawer body scrolls while the heading and the footer actions stay in place.
	</p>

	{#snippet footer()}
		<div class="flex flex-wrap items-center gap-2">
			<Button
				size="sm"
				onclick={() => {
					status = `Approved ${selected?.title ?? 'item'}.`;
					open = false;
				}}
			>
				Approve
			</Button>
			<Button size="sm" variant="outline" onclick={() => (open = false)}>Close</Button>
		</div>
	{/snippet}
</DetailDrawer>
