<script lang="ts">
	import {
		computeSummaryCells,
		formatCellText,
		serializeCsv,
		sortTableRows,
		type DataTableColumn
	} from '#blocks/table-helpers.js';
	import { formatAmountText } from '#lib/catalog.js';
	import type { DemoProps } from './types.js';

	let { locale = 'en' }: DemoProps = $props();

	interface DemoRow {
		id: string;
		name: string;
		amount: number;
	}

	const rows: DemoRow[] = [
		{ id: 'r1', name: 'Quarterly report', amount: 1240.5 },
		{ id: 'r2', name: 'Team offsite', amount: 860 },
		{ id: 'r3', name: 'Software licences', amount: 432.99 }
	];

	const columns: DataTableColumn<DemoRow>[] = [
		{ id: 'name', header: 'Item', accessor: (row) => row.name },
		{
			id: 'amount',
			header: 'Amount',
			accessor: (row) => row.amount,
			align: 'right',
			numeric: true,
			summaryValue: (row) => row.amount,
			summaryFormat: (total) => formatAmountText(locale, total)
		}
	];

	const sortedRows = sortTableRows(rows, columns, [{ id: 'amount', desc: true }]);
	const summaryCells = computeSummaryCells(rows, columns);
	const totalText = summaryCells.find((cell) => cell.columnId === 'amount')?.text ?? '';

	const csvText = serializeCsv(sortedRows, [
		{ header: 'Item', value: (row) => row.name },
		{ header: 'Amount', value: (row) => row.amount }
	]);

	const helperNames = [
		'formatCellText',
		'numericCellClass',
		'columnPriorityClass',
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
			This library item has no visual block of its own. The preview below sorts sample rows with its helpers and shows the CSV it
			serializes.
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
				<tr class="border-b bg-muted/50 text-left">
					<th scope="col" class="px-3 py-2 font-medium">Item</th>
					<th scope="col" class="px-3 py-2 text-right font-medium tabular-nums">Amount</th>
				</tr>
			</thead>
			<tbody>
				{#each sortedRows as row (row.id)}
					<tr class="border-b last:border-b-0">
						<td class="px-3 py-2">{formatCellText(row.name)}</td>
						<td class="px-3 py-2 text-right tabular-nums">{formatAmountText(locale, row.amount)}</td>
					</tr>
				{/each}
			</tbody>
			<tfoot>
				<tr>
					<th scope="row" class="px-3 py-2 text-left font-medium">Total</th>
					<td class="px-3 py-2 text-right font-medium tabular-nums">{totalText}</td>
				</tr>
			</tfoot>
		</table>
	</div>

	<pre class="rounded-lg border bg-muted/40 p-3 font-mono text-xs whitespace-pre-wrap break-all">{csvText}</pre>
</div>
