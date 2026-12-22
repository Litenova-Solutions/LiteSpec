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

	// One extra foot row. Cells hold exact decimal text by column id for money and quantity columns, as TreeRow cells do.
	export interface ReportTreeTotalRow {
		label: string;
		cells: Record<string, string | null>;
	}
</script>

<script lang="ts">
	import { SvelteSet } from 'svelte/reactivity';
	import ChevronDown from '@lucide/svelte/icons/chevron-down';
	import ChevronRight from '@lucide/svelte/icons/chevron-right';
	import * as Alert from '#lib/components/ui/alert/index.js';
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
		locale = undefined,
		labels,
		state = 'ready',
		onDrill = undefined,
		caption = undefined,
		hideZeroRows = $bindable(false),
		showZeroToggle = false,
		showZeroLabel = 'Show zero rows',
		hiddenZeroCountText = undefined,
		imbalanceMessage = null,
		totals = undefined,
		class: className = ''
	}: {
		// The columns in draw order. The first holds the row label; the rest hold values.
		columns: readonly ReportTreeColumn[];
		// The flat rows, each naming its parent. Siblings draw in the order given.
		rows: readonly TreeRow[];
		// The ids of the parents whose children show. Roots always show. Empty by default, so every parent starts closed.
		expanded?: ReadonlySet<string> | undefined;
		// The money and moment patterns of the entry point.
		entryFormats: { money: MoneyPattern; moment: MomentPattern; locale?: string | undefined };
		// Locale whose grouping and decimal separators a money amount carries. Without one, the entry formats locale or the English separators draw.
		locale?: string | undefined;
		labels: ReportTreeLabels;
		// The frame is the same in every state; ready with no rows draws the empty text.
		state?: ReportTreeState | undefined;
		// Runs when the drill button of a leaf row is pressed. A leaf with drillHref draws a link instead.
		onDrill?: ((row: TreeRow) => void) | undefined;
		// Table caption text. Drawn as the table caption and used as the region name when set.
		caption?: string | undefined;
		// Hides leaf rows whose summable cells are all zero.
		hideZeroRows?: boolean;
		// Draws a checkbox that turns the hiding of zero rows on and off.
		showZeroToggle?: boolean | undefined;
		showZeroLabel?: string | undefined;
		// Text naming how many zero rows the hiding holds back, by their count.
		hiddenZeroCountText?: ((count: number) => string) | undefined;
		// A caller-computed imbalance notice, drawn in an alert when non-empty.
		imbalanceMessage?: string | null | undefined;
		// The foot total row: true or undefined draws the exact foot total of every column, false draws none, and a list of foot rows replaces the computed foot with those exact decimal rows.
		totals?: boolean | readonly ReportTreeTotalRow[] | undefined;
		class?: string | undefined;
	} = $props();

	const uid = $props.id();
	const openIds = $derived<ReadonlySet<string>>(expanded ?? new Set<string>());
	const drawn = $derived(
		state === 'ready' && rows.length > 0
			? visibleRows(rows, openIds).filter((entry) => !(hideZeroRows && isZeroLeaf(entry.row)))
			: []
	);
	const parentIds = $derived(new Set(rows.flatMap((row) => (row.parentId === null ? [] : [row.parentId]))));
	const domIds = $derived(new Map(rows.map((row, index) => [row.id, `${uid}-row-${index}`])));
	const foot = $derived(columns.map((column) => footTotal(rows, column)));
	const labelColumn = $derived(columns[0]);
	const summableColumns = $derived(
		columns.slice(1).filter((column) => isSummableColumnKind(column.kind))
	);
	const hasImbalance = $derived(imbalanceMessage !== null && imbalanceMessage !== undefined && imbalanceMessage !== '');
	const showComputedFoot = $derived(totals === undefined || totals === true);
	const extraTotals = $derived<readonly ReportTreeTotalRow[]>(Array.isArray(totals) ? totals : []);

	function isZeroDecimal(text: string | null | undefined): boolean {
		if (text === null || text === undefined) return true;
		return /^-?0+(\.0*)?$/.test(text.trim());
	}

	function isZeroLeaf(row: TreeRow): boolean {
		if (parentIds.has(row.id) || summableColumns.length === 0) return false;
		return summableColumns.every((column) => isZeroDecimal(row.cells[column.id] ?? null));
	}

	const hiddenZeroCount = $derived(rows.filter((row) => isZeroLeaf(row)).length);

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
			locale={locale ?? entryFormats.locale}
			emphasis={strong ? 'total' : 'default'}
			labels={{ none: labels.noAmount }}
		/>
	{:else}
		<span class={cn(strong && 'font-semibold')}>{textOf(column, value)}</span>
	{/if}
{/snippet}

<div class={cn('min-w-0 min-h-24', className)}>
	{#if hasImbalance}
		<Alert.Root variant="destructive" class="mb-3">
			<Alert.Description>{imbalanceMessage}</Alert.Description>
		</Alert.Root>
	{/if}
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
		<div class="mb-2 flex flex-wrap items-center justify-between gap-tight print:hidden">
			<div class="flex flex-wrap items-center gap-2">
				{#if showZeroToggle}
					<label class="inline-flex min-h-11 min-w-11 cursor-pointer items-center gap-1.5 text-sm md:min-h-6 md:min-w-6">
						<input
							type="checkbox"
							class="size-4 accent-primary"
							checked={!hideZeroRows}
							onchange={(event) => {
								hideZeroRows = !event.currentTarget.checked;
							}}
						/>
						<span>{showZeroLabel}</span>
					</label>
				{/if}
				{#if hideZeroRows && hiddenZeroCount > 0}
					<span class="text-xs text-muted-foreground">
						{hiddenZeroCountText?.(hiddenZeroCount) ?? `${hiddenZeroCount} hidden`}
					</span>
				{/if}
			</div>
			<div class="ms-auto flex flex-wrap justify-end gap-tight">
				<Button variant="outline" size="sm" onclick={expandEverything}>{labels.expandAll}</Button>
				<Button variant="outline" size="sm" onclick={collapseEverything}>{labels.collapseAll}</Button>
			</div>
		</div>
		<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
		<div role="region" aria-label={caption ?? labels.caption} tabindex="0" class="relative overflow-x-auto overflow-y-hidden print:overflow-visible">
			<table class="w-full text-sm">
				{#if caption !== undefined}
					<caption class="caption-top p-2 text-start text-sm font-medium">{caption}</caption>
				{/if}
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
				{#if showComputedFoot || extraTotals.length > 0}
					<tfoot>
						{#if showComputedFoot}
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
						{/if}
						{#each extraTotals as totalRow, totalIndex (totalIndex)}
							<tr class="border-t font-semibold">
								{#each columns as column, index (column.id)}
									{#if index === 0}
										<th scope="row" class="sticky print:static start-0 z-10 min-w-40 bg-background p-2 text-start">{totalRow.label}</th>
									{:else}
										<td class={cn('p-2 whitespace-nowrap', alignOf(column))}>
											{@render amount(column, totalRow.cells[column.id] ?? null, true)}
										</td>
									{/if}
								{/each}
								<td class="p-2 print:hidden"></td>
							</tr>
						{/each}
					</tfoot>
				{/if}
			</table>
		</div>
	{/if}
</div>
