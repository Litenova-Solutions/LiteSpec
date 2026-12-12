<script lang="ts">
	import {
		computeSummaryCells,
		formatCellText,
		serializeCsv,
		sortTableRows,
		type DataTableColumn,
		type DecimalText
	} from '#blocks/table-helpers.js';
	import { formatAmountText, formatCountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	interface DemoRow {
		id: string;
		name: string;
		amount: DecimalText;
	}

	// Stress expands the row set, so the sorted table, the total, and the
	// serialized CSV all grow together.
	const rows: DemoRow[] = $derived(
		stress
			? [
					{ id: 'r1', name: 'Quarterly report', amount: '1240.50' },
					{ id: 'r2', name: 'Team offsite', amount: '860.00' },
					{ id: 'r3', name: 'Software licences', amount: '432.99' },
					{ id: 'r4', name: 'Office supplies', amount: '148.25' },
					{ id: 'r5', name: 'Travel to client site', amount: '612.40' },
					{ id: 'r6', name: 'Website maintenance', amount: '980.00' },
					{ id: 'r7', name: 'Conference tickets', amount: '2150.00' },
					{ id: 'r8', name: 'Hardware replacement', amount: '1899.99' }
				]
			: [
					{ id: 'r1', name: 'Quarterly report', amount: '1240.50' },
					{ id: 'r2', name: 'Team offsite', amount: '860.00' },
					{ id: 'r3', name: 'Software licences', amount: '432.99' }
				]
	);

	const columns: DataTableColumn<DemoRow>[] = $derived([
		{ id: 'name', header: 'Item', kind: 'text', accessor: (row) => row.name },
		{
			id: 'amount',
			header: 'Amount',
			accessor: (row) => row.amount,
			kind: 'money',
			summaryValue: (row) => row.amount,
			summaryFormat: (total) => formatAmountText(locale, Number(total))
		}
	]);

	const sortedRows = $derived(sortTableRows(rows, columns, [{ id: 'amount', desc: true }]));
	const summaryCells = $derived(computeSummaryCells(rows, columns));
	const totalText = $derived(
		summaryCells.find((cell) => cell.columnId === 'amount')?.text ?? ''
	);

	const csvText = $derived(
		serializeCsv(sortedRows, [
			{ header: 'Item', value: (row) => row.name },
			{ header: 'Amount', value: (row) => row.amount }
		])
	);

	const helperNames = [
		'formatCellText',
		'columnKindCellClass',
		'columnTruncates',
		'isSummableColumnKind',
		'columnPriorityClass',
		'compareDecimalText',
		'sumDecimalText',
		'compareTableValues',
		'sortTableRows',
		'groupTableRows',
		'computeSummaryCells',
		'escapeCsvCell',
		'serializeCsv',
		'downloadCsv',
		'createClientTableQuery'
	];
</script>

<div class="space-y-4">
	<div>
		<h2 class="text-base font-semibold tracking-tight">Shared table types and functions</h2>
		<p class="mt-1 max-w-prose text-sm text-muted-foreground">
			This library item has no visual block of its own. The preview below sorts {formatCountText(locale, rows.length)}
			sample rows with its helpers and shows the CSV it serializes.
		</p>
	</div>

	<ul class="flex flex-wrap gap-1.5">
		{#each helperNames as name (name)}
			<li class="rounded-md bg-secondary px-2 py-1 font-mono text-xs font-medium text-secondary-foreground">{name}</li>
		{/each}
	</ul>

	<div class="overflow-x-auto overflow-y-hidden rounded-lg border">
		<table class="w-full text-sm">
			<caption class="sr-only">Sample rows sorted by amount, descending</caption>
			<thead>
				<tr class="border-b bg-muted/50 text-start">
					<th scope="col" class="px-3 py-2 font-medium">Item</th>
					<th scope="col" class="px-3 py-2 text-end font-medium tabular-nums">Amount</th>
				</tr>
			</thead>
			<tbody>
				{#each sortedRows as row (row.id)}
					<tr class="border-b last:border-b-0">
						<td class="px-3 py-2">{formatCellText(row.name)}</td>
						<td class="px-3 py-2 text-end tabular-nums">{formatAmountText(locale, Number(row.amount))}</td>
					</tr>
				{/each}
			</tbody>
			<tfoot>
				<tr>
					<th scope="row" class="px-3 py-2 text-start font-medium">Total</th>
					<td class="px-3 py-2 text-end font-medium tabular-nums">{totalText}</td>
				</tr>
			</tfoot>
		</table>
	</div>

	<!-- svelte-ignore a11y_no_noninteractive_tabindex -- focusable keyboard scroll container -->
	<div role="region" tabindex={0} aria-label="CSV output" class="overflow-x-auto rounded-lg border bg-muted/40 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">
		<pre class="p-3 font-mono text-xs whitespace-pre">{csvText}</pre>
	</div>
</div>
