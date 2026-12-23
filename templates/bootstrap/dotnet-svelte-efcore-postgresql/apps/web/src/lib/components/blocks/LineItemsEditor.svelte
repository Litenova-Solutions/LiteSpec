<script lang="ts" module>
	import type { LineItemErrorCode } from './line-items-helpers.js';

	// Words the item draws. The consumer supplies them localized; the functions take the line number or the amount text.
	export type LineItemsEditorLabels = {
		// Visible caption of the grid. The region is named by it.
		caption: string;
		// Header text by column name.
		columns: Record<string, string>;
		// Accessible name of one cell: the header and the line number.
		cellName: (header: string, line: number) => string;
		add: string;
		remove: (line: number) => string;
		moveUp: (line: number) => string;
		moveDown: (line: number) => string;
		total: string;
		debit: string;
		credit: string;
		difference: string;
		balanced: string;
		outOfBalance: (amount: string) => string;
		skipped: (count: number) => string;
		// Message by error code, drawn beside the cell.
		errors: Record<LineItemErrorCode, string>;
		// Announced and drawn after a removal, with the Undo action.
		removed: (line: number) => string;
		undo: string;
		empty: string;
		// Reason drawn when Add is unavailable at the maximum.
		maxReached: (max: number) => string;
		// Placeholder option of a choice column.
		choose: string;
		// Accessible name of a missing amount in the footer.
		none: string;
	};

	// An error the server returned, by line index and column name. It is drawn beside the cell and wins over a local one.
	export type LineItemsEditorError = { rowIndex: number; column: string; message: string };
</script>

<script lang="ts">
	import { SvelteSet } from 'svelte/reactivity';
	import { tick } from 'svelte';
	import PlusIcon from '@lucide/svelte/icons/plus';
	import XIcon from '@lucide/svelte/icons/x';
	import ChevronUpIcon from '@lucide/svelte/icons/chevron-up';
	import ChevronDownIcon from '@lucide/svelte/icons/chevron-down';
	import { Button } from '#lib/components/ui/button/index.js';
	import * as NativeSelect from '#lib/components/ui/native-select/index.js';
	import { cn } from '#lib/utils.js';
	import Money from './Money.svelte';
	import { formatMoneyInputText, parseMoneyText } from './money-input-helpers.js';
	import {
		addRow,
		balanceOf,
		cellTextOf,
		lineCellId,
		lineIdKey,
		lineTotal,
		moveRow,
		removeRow,
		restoreRow,
		validateRows,
		withLineIds,
		type LineItem,
		type LineItemColumn
	} from './line-items-helpers.js';
	import { formatMoney, type Money as MoneyValue } from './value-format.js';

	let {
		columns,
		rows = $bindable([]),
		currency,
		balance,
		totalColumn,
		minRows = 0,
		maxRows,
		labels,
		errors = [],
		disabled = false,
		reorderable = false,
		locale = 'en-GB',
		onChange,
		id = undefined,
		class: className
	}: {
		// The columns, in order. The kind decides the input and its check.
		columns: readonly LineItemColumn[];
		// The lines. Each line is a record of cell text by column name; the editor adds the hidden id it keys by.
		rows?: LineItem[];
		// The ISO 4217 code of the money columns and of the footer.
		currency: string;
		// Debit and credit columns. When given, the footer shows the balance instead of one running total.
		balance?: { debit: string; credit: string } | undefined;
		// The money column the running total sums. The first money column by default.
		totalColumn?: string | undefined;
		minRows?: number | undefined;
		maxRows?: number | undefined;
		labels: LineItemsEditorLabels;
		errors?: readonly LineItemsEditorError[] | undefined;
		disabled?: boolean | undefined;
		// Draws Move up and Move down buttons on each line.
		reorderable?: boolean | undefined;
		locale?: string | undefined;
		// Called with the new lines after each change.
		onChange?: ((rows: LineItem[]) => void) | undefined;
		// The base of the cell ids, so a form error summary can link to a cell with lineCellId. Generated when absent.
		id?: string | undefined;
		class?: string | undefined;
	} = $props();

	const generatedId = $props.id();
	const baseId = $derived(id ?? generatedId);
	const captionId = $derived(`${baseId}-caption`);
	let table = $state<HTMLTableElement | null>(null);

	// Lines always carry their hidden id; a consumer line without one gets it here, and until then the list keys it by index.
	$effect(() => {
		if (rows.some((row) => typeof row[lineIdKey] !== 'string' || row[lineIdKey] === '')) rows = withLineIds(rows);
	});

	const moneyColumn = $derived(columns.find((column) => column.kind === 'money'));
	const totalName = $derived(totalColumn ?? moneyColumn?.name);
	const total = $derived(totalName === undefined ? null : lineTotal(rows, totalName, currency, locale));
	const balanceOfRows = $derived(balance === undefined ? null : balanceOf(rows, balance.debit, balance.credit, currency, locale));
	const canAdd = $derived(!disabled && (maxRows === undefined || rows.length < maxRows));
	const canRemove = $derived(!disabled && rows.length > minRows);

	// A local error is drawn for a cell the user has left, or one that already holds text that does not parse. A blank cell waits.
	const touched = new SvelteSet<string>();
	const localErrors = $derived(validateRows(rows, columns, currency, locale));

	const errorByCell = $derived.by(() => {
		const map = new Map<string, string>();
		for (const error of localErrors) {
			const row = rows[error.rowIndex];
			if (row === undefined) continue;
			const key = `${row[lineIdKey]}:${error.column}`;
			if (touched.has(key) || cellTextOf(row, error.column).trim() !== '') map.set(key, labels.errors[error.code]);
		}
		for (const error of errors) {
			const row = rows[error.rowIndex];
			if (row !== undefined) map.set(`${row[lineIdKey]}:${error.column}`, error.message);
		}
		return map;
	});

	// Text of the last settled change, read by assistive technology once focus leaves the grid.
	let announced = $state('');
	// The last removed line and where it stood, offered back by Undo until the next change.
	let pending = $state<{ row: LineItem; index: number } | null>(null);

	function commit(next: LineItem[]): void {
		rows = next;
		onChange?.(next);
	}

	function keyOf(row: LineItem, column: string): string {
		return `${row[lineIdKey]}:${column}`;
	}

	function cellId(rowIndex: number, columnIndex: number): string {
		return lineCellId(baseId, rowIndex, columnIndex);
	}

	function setCell(index: number, column: string, text: string): void {
		pending = null;
		commit(rows.map((row, position) => (position === index ? { ...row, [column]: text } : row)));
	}

	// A money cell is parsed when it is left: a valid amount is drawn in the locale's form, and an invalid one keeps its text.
	function leaveCell(index: number, column: LineItemColumn): void {
		const row = rows[index];
		if (row === undefined) return;
		touched.add(keyOf(row, column.name));
		if (column.kind !== 'money') return;
		const parsed = parseMoneyText(cellTextOf(row, column.name), currency, { locale });
		if (parsed.ok) {
			const shown = formatMoneyInputText(parsed.amount, currency, { locale });
			if (shown !== cellTextOf(row, column.name)) setCell(index, column.name, shown);
		}
	}

	function settle(): void {
		if (balanceOfRows !== null) {
			const state = balanceOfRows.balanced
				? labels.balanced
				: labels.outOfBalance(formatMoney(balanceOfRows.difference, currency, 'code-and-decimals-with-the-column-totals-at-the-foot', locale));
			announced = `${labels.debit} ${formatMoney(balanceOfRows.debit, currency, 'code-and-decimals-with-the-column-totals-at-the-foot', locale)}, ${labels.credit} ${formatMoney(balanceOfRows.credit, currency, 'code-and-decimals-with-the-column-totals-at-the-foot', locale)}, ${state}`;
		} else if (total !== null && totalName !== undefined) {
			announced = `${labels.total} ${formatMoney(total.total, currency, 'code-and-decimals-with-the-column-totals-at-the-foot', locale)}`;
		}
	}

	function focusFirstCellOf(id: string): void {
		table?.querySelector<HTMLElement>(`tr[data-line-id="${id}"] input, tr[data-line-id="${id}"] select`)?.focus();
	}

	function add(): void {
		if (!canAdd) return;
		pending = null;
		const next = addRow(rows, columns, maxRows);
		const added = next[next.length - 1];
		commit(next);
		if (added !== undefined) {
			const id = added[lineIdKey] ?? '';
			void tick().then(() => focusFirstCellOf(id));
		}
	}

	function remove(index: number): void {
		const row = rows[index];
		if (row === undefined || !canRemove) return;
		pending = { row, index };
		commit(removeRow(rows, index, minRows));
		settle();
	}

	function undo(): void {
		if (pending === null) return;
		const { row, index } = pending;
		pending = null;
		commit(restoreRow(rows, row, index));
		const id = row[lineIdKey] ?? '';
		void tick().then(() => focusFirstCellOf(id));
	}

	function move(index: number, to: number): void {
		pending = null;
		commit(moveRow(rows, index, to));
	}

	// Enter in the last cell of the last line adds a line when the maximum allows it, and focuses its first cell.
	function handleKeydown(event: KeyboardEvent, rowIndex: number, columnIndex: number): void {
		if (event.key !== 'Enter') return;
		if (rowIndex !== rows.length - 1 || columnIndex !== columns.length - 1) return;
		event.preventDefault();
		if (canAdd) add();
	}

	function widthClass(column: LineItemColumn): string {
		if (column.width === 'narrow') return 'min-w-24';
		if (column.width === 'wide') return 'min-w-56';
		return 'min-w-36';
	}

	const moneyPattern = 'code-and-decimals-with-the-column-totals-at-the-foot';
	const footerMoney = (amount: string): MoneyValue => ({ amount, currency });
</script>

<div class={cn('@container grid min-w-0 gap-tight', className)}>
	<!-- svelte-ignore a11y_no_noninteractive_tabindex -- scrollable region is focusable so keyboard users can scroll it -->
	<div role="region" tabindex="0" aria-labelledby={captionId} class="relative min-w-0 overflow-x-auto overflow-y-hidden">
		<!-- The explicit roles keep the table semantics when the layout below the 2xl container width draws each line as a block. -->
		<!-- svelte-ignore a11y_no_redundant_roles -->
		<table bind:this={table} role="table" class="block w-full border-collapse text-sm @2xl:table @2xl:min-w-max" onfocusout={(event) => {
			if (!(event.relatedTarget instanceof Node) || !table?.contains(event.relatedTarget)) settle();
		}}>
			<caption id={captionId} class="block text-start font-medium @2xl:table-caption">{labels.caption}</caption>
			<!-- svelte-ignore a11y_no_redundant_roles -->
			<thead role="rowgroup" class="sr-only @2xl:not-sr-only @2xl:table-header-group">
				<!-- svelte-ignore a11y_no_redundant_roles -->
				<tr role="row">
					{#each columns as column, columnIndex (column.name)}
						<th scope="col" role="columnheader" class={cn('border-b px-2 py-1.5 font-medium text-muted-foreground', widthClass(column), column.kind === 'money' || column.kind === 'quantity' ? 'text-end' : 'text-start')}>
							{labels.columns[column.name] ?? column.name}
						</th>
					{/each}
					<th scope="col" role="columnheader" class="border-b px-2 py-1.5 text-end font-medium text-muted-foreground">
						<span class="sr-only">{labels.add}</span>
					</th>
				</tr>
			</thead>
			<!-- svelte-ignore a11y_no_redundant_roles -->
			<tbody role="rowgroup" class="block @2xl:table-row-group">
				{#each rows as row, rowIndex (row[lineIdKey] ?? rowIndex)}
					{@const line = rowIndex + 1}
					<!-- svelte-ignore a11y_no_redundant_roles -->
					<tr
						role="row"
						data-line-id={row[lineIdKey]}
						class="mb-2 grid grid-cols-2 gap-x-2 gap-y-2 rounded-lg border p-2 align-top @2xl:mb-0 @2xl:table-row @2xl:rounded-none @2xl:border-0 @2xl:p-0"
					>
						{#each columns as column, columnIndex (column.name)}
							{@const key = keyOf(row, column.name)}
							{@const message = errorByCell.get(key)}
							{@const header = labels.columns[column.name] ?? column.name}
							<td role="cell" class={cn('block min-w-0 px-1 py-1 @2xl:table-cell', (column.kind === 'text') && 'col-span-2 @2xl:col-span-1')}>
								<span aria-hidden="true" class="mb-1 block text-xs text-muted-foreground @2xl:hidden">{header}</span>
								{#if column.kind === 'choice'}
									<NativeSelect.Root
										class="h-11 w-full @2xl:h-8"
										aria-label={labels.cellName(header, line)}
										aria-invalid={message !== undefined}
										aria-describedby={message !== undefined ? cellId(rowIndex, columnIndex) + '-error' : undefined}
										{disabled}
										value={cellTextOf(row, column.name)}
										onchange={(event) => {
											setCell(rowIndex, column.name, event.currentTarget.value);
											touched.add(key);
										}}
										onkeydown={(event) => handleKeydown(event, rowIndex, columnIndex)}
									>
										<NativeSelect.Option value="">{labels.choose}</NativeSelect.Option>
										{#each column.choices ?? [] as choice (choice)}
											<NativeSelect.Option value={choice}>{choice}</NativeSelect.Option>
										{/each}
									</NativeSelect.Root>
								{:else}
									<input
										id={cellId(rowIndex, columnIndex)}
										type="text"
										inputmode={column.kind === 'money' ? 'decimal' : column.kind === 'quantity' ? 'numeric' : 'text'}
										autocomplete="off"
										value={cellTextOf(row, column.name)}
										aria-label={labels.cellName(header, line)}
										aria-required={column.required === true}
										aria-invalid={message !== undefined}
										aria-describedby={message !== undefined ? cellId(rowIndex, columnIndex) + '-error' : undefined}
										{disabled}
										class={cn(
											'h-11 w-full min-w-0 rounded-lg @2xl:h-8 border border-input bg-transparent px-2 text-sm outline-none focus-visible:ring-3 focus-visible:ring-ring/50 aria-invalid:border-destructive',
											(column.kind === 'money' || column.kind === 'quantity') && 'text-end tabular-nums'
										)}
										oninput={(event) => setCell(rowIndex, column.name, event.currentTarget.value)}
										onblur={() => leaveCell(rowIndex, column)}
										onkeydown={(event) => handleKeydown(event, rowIndex, columnIndex)}
									/>
								{/if}
								{#if message !== undefined}
									<p id={cellId(rowIndex, columnIndex) + '-error'} class="mt-1 text-xs text-destructive">{message}</p>
								{/if}
							</td>
						{/each}
						<td role="cell" class="col-span-2 block px-1 py-1 @2xl:table-cell">
							<div class="flex justify-end gap-1">
								{#if reorderable}
									<Button variant="ghost" size="icon" class="size-11 @2xl:size-8" aria-label={labels.moveUp(line)} disabled={disabled || rowIndex === 0} onclick={() => move(rowIndex, rowIndex - 1)}>
										<ChevronUpIcon />
									</Button>
									<Button variant="ghost" size="icon" class="size-11 @2xl:size-8" aria-label={labels.moveDown(line)} disabled={disabled || rowIndex === rows.length - 1} onclick={() => move(rowIndex, rowIndex + 1)}>
										<ChevronDownIcon />
									</Button>
								{/if}
								<Button variant="ghost" size="icon" class="size-11 @2xl:size-8" aria-label={labels.remove(line)} disabled={!canRemove} onclick={() => remove(rowIndex)}>
									<XIcon />
								</Button>
							</div>
						</td>
					</tr>
				{:else}
					<!-- svelte-ignore a11y_no_redundant_roles -->
					<tr role="row">
						<td role="cell" colspan={columns.length + 1} class="block px-2 py-3 text-muted-foreground @2xl:table-cell">{labels.empty}</td>
					</tr>
				{/each}
			</tbody>
		</table>
	</div>

	<div class="flex flex-wrap items-center justify-between gap-tight">
		<Button variant="outline" aria-disabled={!canAdd} disabled={disabled} onclick={add}>
			<PlusIcon />
			{labels.add}
		</Button>
		{#if !canAdd && !disabled && maxRows !== undefined}
			<p class="text-sm text-muted-foreground">{labels.maxReached(maxRows)}</p>
		{/if}
	</div>

	<p role="status" aria-live="polite" class="text-sm">
		{#if pending !== null}
			{labels.removed(pending.index + 1)}
			<Button variant="link" size="sm" onclick={undo}>{labels.undo}</Button>
		{/if}
	</p>

	<p class="sr-only" aria-live="polite">{announced}</p>

	{#if balanceOfRows !== null}
		<dl class="grid gap-tight">
			<div class="flex justify-between gap-tight">
				<dt class="text-muted-foreground">{labels.debit}</dt>
				<dd><Money value={footerMoney(balanceOfRows.debit)} pattern={moneyPattern} {locale} labels={{ none: labels.none }} /></dd>
			</div>
			<div class="flex justify-between gap-tight">
				<dt class="text-muted-foreground">{labels.credit}</dt>
				<dd><Money value={footerMoney(balanceOfRows.credit)} pattern={moneyPattern} {locale} labels={{ none: labels.none }} /></dd>
			</div>
			<div class="flex justify-between gap-tight font-medium">
				<dt>{labels.difference}</dt>
				<dd class={cn('text-end', balanceOfRows.balanced ? 'text-foreground' : 'text-destructive')}>
					{balanceOfRows.balanced
						? labels.balanced
						: labels.outOfBalance(formatMoney(balanceOfRows.difference, currency, moneyPattern, locale))}
				</dd>
			</div>
		</dl>
	{:else if total !== null}
		<div class="flex items-baseline justify-between gap-tight">
			<span class="font-medium">{labels.total}</span>
			<Money value={footerMoney(total.total)} pattern={moneyPattern} {locale} emphasis="total" labels={{ none: labels.none }} />
		</div>
	{/if}
	{#if total !== null && total.skipped > 0}
		<p class="text-sm text-muted-foreground">{labels.skipped(total.skipped)}</p>
	{/if}
</div>
