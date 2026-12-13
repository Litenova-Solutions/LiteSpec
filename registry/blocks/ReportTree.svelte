<script lang="ts" module>
	import type { ReportTreeColumn, TreeRow } from './report-tree-helpers.js';

	export type { ReportTreeColumn, TreeRow };

	// Words the item draws. The consumer supplies them localized.
	export type ReportTreeLabels = {
		// Accessible name of the region. It is not drawn.
		caption: string;
		// Accessible name of the button that opens a parent row, by the row's label.
		expand: (rowLabel: string) => string;
		// Accessible name of the button that closes a parent row, by the row's label.
		collapse: (rowLabel: string) => string;
		// Accessible name of the drill link or button of a leaf row, by the row's label.
		drill: (rowLabel: string) => string;
		// Visible text of the drill link or button.
		drillText: string;
		// Header of the drill column. Read by a screen reader; not drawn.
		actions: string;
		expandAll: string;
		collapseAll: string;
		// Name of the foot row.
		total: string;
		// Accessible name of a missing amount, drawn as a dash.
		noAmount: string;
		loading: string;
		empty: string;
		error: string;
	};

	export type ReportTreeState = 'ready' | 'loading' | 'empty' | 'error';
</script>

<script lang="ts">
	import { SvelteSet } from 'svelte/reactivity';
	import ChevronDown from '@lucide/svelte/icons/chevron-down';
	import ChevronRight from '@lucide/svelte/icons/chevron-right';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import Money from './Money.svelte';
	import {
		collapseAll,
		expandAll,
		footTotal,
		moneyOf,
		subtotalOf,
		toggleExpanded,
		visibleRows
	} from './report-tree-helpers.js';
	import { isSummableColumnKind, type DecimalText } from './table-helpers.js';
	import { formatDay, formatMoment, type MomentPattern, type MoneyPattern } from './value-format.js';

	let {
		columns,
		rows,
		expanded = $bindable(new SvelteSet<string>()),
		entryFormats,
		labels,
		state = 'ready',
		onDrill = undefined,
		class: className = ''
	}: {
		// The columns in draw order. The first holds the row label; the rest hold values.
		columns: readonly ReportTreeColumn[];
		// The flat rows, each naming its parent. Siblings draw in the order given.
		rows: readonly TreeRow[];
		// The ids of the parents whose children show. Roots always show. Empty by default, so every parent starts closed.
		expanded?: ReadonlySet<string> | undefined;
		// The money and moment patterns of the entry point.
		entryFormats: { money: MoneyPattern; moment: MomentPattern };
		labels: ReportTreeLabels;
		// The frame is the same in every state; ready with no rows draws the empty text.
		state?: ReportTreeState | undefined;
		// Runs when the drill button of a leaf row is pressed. A leaf with drillHref draws a link instead.
		onDrill?: ((row: TreeRow) => void) | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const openIds = $derived<ReadonlySet<string>>(expanded ?? new Set<string>());
	const drawn = $derived(state === 'ready' && rows.length > 0 ? visibleRows(rows, openIds) : []);
	const parentIds = $derived(new Set(rows.flatMap((row) => (row.parentId === null ? [] : [row.parentId]))));
	const domIds = $derived(new Map(rows.map((row, index) => [row.id, `${uid}-row-${index}`])));
	const foot = $derived(columns.map((column) => footTotal(rows, column)));
	const labelColumn = $derived(columns[0]);

	function domIdOf(id: string): string {
		return domIds.get(id) ?? '';
	}

	function childIdsOf(id: string): string {
		return rows
			.filter((row) => row.parentId === id)
			.map((row) => domIdOf(row.id))
			.join(' ');
	}

	function labelOf(row: TreeRow): string {
		return labelColumn === undefined ? row.id : (row.cells[labelColumn.id] ?? '');
	}

	// A parent draws the subtotal of its leaves in a summable column; every other cell draws its own value.
	function amountOf(row: TreeRow, column: ReportTreeColumn): DecimalText | null {
		if (parentIds.has(row.id) && isSummableColumnKind(column.kind)) {
			return subtotalOf(rows, row.id, column);
		}
		return row.cells[column.id] ?? null;
	}

	function textOf(column: ReportTreeColumn, value: DecimalText | null): string {
		if (value === null) return '';
		if (column.kind === 'date-time') return formatMoment(value, entryFormats.moment);
		if (column.kind === 'date') return formatDay(value);
		return value;
	}

	function alignOf(column: ReportTreeColumn): string {
		return column.kind === 'money' || column.kind === 'quantity' ? 'text-end tabular-nums' : 'text-start';
	}

	function toggle(id: string): void {
		expanded = toggleExpanded(openIds, id);
	}

	function expandEverything(): void {
		expanded = expandAll(rows);
	}

	function collapseEverything(): void {
		expanded = collapseAll();
	}
</script>

{#snippet amount(column: ReportTreeColumn, value: DecimalText | null, strong: boolean)}
	{#if column.kind === 'money'}
		<Money
			value={moneyOf(column, value)}
			pattern={entryFormats.money}
			emphasis={strong ? 'total' : 'default'}
			labels={{ none: labels.noAmount }}
		/>
	{:else}
		<span class={cn(strong && 'font-semibold')}>{textOf(column, value)}</span>
	{/if}
{/snippet}

<div class={cn('min-w-0 min-h-24', className)}>
	{#if state === 'loading'}
		<div aria-busy="true">
			<span class="sr-only">{labels.loading}</span>
			<div class="space-y-3" aria-hidden="true">
				<Skeleton class="h-4 w-full" />
				<Skeleton class="h-4 w-2/3" />
			</div>
		</div>
	{:else if state === 'error'}
		<p class="text-sm text-destructive" role="alert">{labels.error}</p>
	{:else if state === 'empty' || rows.length === 0}
		<p class="text-muted-foreground text-sm">{labels.empty}</p>
	{:else}
		<div class="mb-2 flex flex-wrap justify-end gap-tight print:hidden">
			<Button variant="outline" size="sm" onclick={expandEverything}>{labels.expandAll}</Button>
			<Button variant="outline" size="sm" onclick={collapseEverything}>{labels.collapseAll}</Button>
		</div>
		<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
		<div role="region" aria-label={labels.caption} tabindex="0" class="relative overflow-x-auto overflow-y-hidden print:overflow-visible">
			<table class="w-full text-sm">
				<thead class="print:table-header-group">
					<tr class="border-b text-muted-foreground">
						{#each columns as column, index (column.id)}
							<th
								scope="col"
								class={cn(
									'p-2 font-medium whitespace-nowrap',
									alignOf(column),
									index === 0 && 'sticky print:static start-0 z-10 min-w-40 whitespace-normal bg-background text-start'
								)}>{column.header}</th
							>
						{/each}
						<th scope="col" class="p-2 font-medium print:hidden"><span class="sr-only">{labels.actions}</span></th>
					</tr>
				</thead>
				<tbody>
					{#each drawn as entry (entry.row.id)}
						{@const label = labelOf(entry.row)}
						<tr id={domIdOf(entry.row.id)} class="border-b print:break-inside-avoid">
							{#each columns as column, index (column.id)}
								{#if index === 0}
									<th
										scope="row"
										class="sticky print:static start-0 z-10 min-w-40 bg-background p-2 text-start font-normal"
									>
										<div
											class="flex items-center gap-tight"
											style:padding-inline-start={`${entry.depth * 1.25}rem`}
										>
											{#if entry.hasChildren}
												<Button
													variant="ghost"
													size="icon-sm"
													aria-expanded={entry.expanded}
													aria-controls={entry.expanded ? childIdsOf(entry.row.id) : undefined}
													aria-label={entry.expanded ? labels.collapse(label) : labels.expand(label)}
													onclick={() => toggle(entry.row.id)}
												>
													{#if entry.expanded}
														<ChevronDown aria-hidden="true" />
													{:else}
														<ChevronRight aria-hidden="true" />
													{/if}
												</Button>
											{:else}
												<span class="inline-block size-7 shrink-0" aria-hidden="true"></span>
											{/if}
											<span class="min-w-0 break-words">{label}</span>
										</div>
									</th>
								{:else}
									<td class={cn('p-2 whitespace-nowrap', alignOf(column))}>
										{@render amount(column, amountOf(entry.row, column), entry.hasChildren)}
									</td>
								{/if}
							{/each}
							<td class="p-2 text-end whitespace-nowrap print:hidden">
								{#if !entry.hasChildren && entry.row.drillHref !== undefined}
									<Button variant="link" size="sm" href={entry.row.drillHref} aria-label={labels.drill(label)}
										>{labels.drillText}</Button
									>
								{:else if !entry.hasChildren && onDrill !== undefined}
									<Button variant="link" size="sm" aria-label={labels.drill(label)} onclick={() => onDrill(entry.row)}
										>{labels.drillText}</Button
									>
								{/if}
							</td>
						</tr>
					{/each}
				</tbody>
				<tfoot>
					<tr class="border-t font-semibold">
						{#each columns as column, index (column.id)}
							{#if index === 0}
								<th scope="row" class="sticky print:static start-0 z-10 min-w-40 bg-background p-2 text-start">{labels.total}</th>
							{:else}
								{@const total = foot[index] ?? null}
								<td class={cn('p-2 whitespace-nowrap', alignOf(column))}>
									{#if total !== null}
										{@render amount(column, total, true)}
									{/if}
								</td>
							{/if}
						{/each}
						<td class="p-2 print:hidden"></td>
					</tr>
				</tfoot>
			</table>
		</div>
	{/if}
</div>
