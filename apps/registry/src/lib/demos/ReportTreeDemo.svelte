<script lang="ts">
	import ReportTree, {
		type ReportTreeColumn,
		type ReportTreeLabels,
		type ReportTreeState,
		type TreeRow
	} from '#blocks/ReportTree.svelte';
	import { expandAll, validateTree } from '#blocks/report-tree-helpers.js';
	import type { DemoProps } from './types.js';

	let { stress = false, locale = 'en' }: DemoProps = $props();

	const english: ReportTreeLabels = {
		caption: 'Expense report by category',
		expand: (rowLabel) => `Expand ${rowLabel}`,
		collapse: (rowLabel) => `Collapse ${rowLabel}`,
		drill: (rowLabel) => `Open the transactions of ${rowLabel}`,
		drillText: 'Transactions',
		actions: 'Actions',
		expandAll: 'Expand all',
		collapseAll: 'Collapse all',
		total: 'Total',
		noAmount: 'No amount',
		loading: 'Loading the report',
		empty: 'No expenses in this report.',
		error: 'The report could not be drawn because its rows contain a cycle.'
	};

	const dutch: ReportTreeLabels = {
		caption: 'Onkostenrapport per categorie',
		expand: (rowLabel) => `Open ${rowLabel}`,
		collapse: (rowLabel) => `Sluit ${rowLabel}`,
		drill: (rowLabel) => `De transacties van ${rowLabel} openen`,
		drillText: 'Transacties',
		actions: 'Acties',
		expandAll: 'Alles openen',
		collapseAll: 'Alles sluiten',
		total: 'Totaal',
		noAmount: 'Geen bedrag',
		loading: 'Het rapport laden',
		empty: 'Geen uitgaven in dit rapport.',
		error: 'Het rapport kon niet worden getekend omdat de rijen een cyclus bevatten.'
	};

	const labels = $derived(locale === 'nl' ? dutch : english);

	let opened = $state('');

	const columns: ReportTreeColumn[] = [
		{ id: 'line', header: 'Report line', kind: 'text' },
		{ id: 'items', header: 'Items', kind: 'quantity' },
		{ id: 'amount', header: 'Amount', kind: 'money', currency: 'EUR' },
		{ id: 'spentOn', header: 'Spent on', kind: 'date' }
	];

	const formats = {
		money: 'code-and-the-currency-s-own-decimals',
		moment: 'one-form-per-table-with-the-zone-stated-once'
	} as const;

	function parent(id: string, parentId: string | null, line: string): TreeRow {
		return { id, parentId, cells: { line, items: null, amount: null, spentOn: null } };
	}

	function leaf(
		id: string,
		parentId: string,
		line: string,
		items: string,
		amount: string,
		spentOn: string,
		drillHref?: string
	): TreeRow {
		return { id, parentId, cells: { line, items, amount, spentOn }, drillHref };
	}

	// Expense report of the expense product: two categories, each with sub-categories, and expenses at the leaves.
	// The coffee sub-category holds 0.10 and 0.20, so its subtotal is 0.30 exactly.
	const report = $derived<TreeRow[]>([
		parent('travel', null, 'Travel'),
		parent('flights', 'travel', 'Flights'),
		leaf('flight-lisbon', 'flights', 'Flight to Lisbon', '1', '186.40', '2026-11-03', '#expense-flight-lisbon'),
		leaf('airport-transfer', 'flights', 'Airport transfer', '1', '24.50', '2026-11-03', '#expense-airport-transfer'),
		parent('lodging', 'travel', 'Lodging'),
		leaf(
			'hotel',
			'lodging',
			stress
				? 'Hotel for the three nights of the regional archive conference in Porto, with breakfast and the late checkout that the client approved'
				: 'Hotel, two nights',
			'2',
			'240.00',
			'2026-11-04',
			'#expense-hotel'
		),
		parent('meals', null, 'Meals'),
		parent('coffee', 'meals', 'Coffee'),
		leaf('coffee-station', 'coffee', 'Coffee at the station', '1', '0.10', '2026-11-05', '#expense-coffee-station'),
		leaf('coffee-client', 'coffee', 'Coffee with the client', '1', '0.20', '2026-11-05', '#expense-coffee-client'),
		parent('client-lunches', 'meals', 'Client lunches'),
		leaf('lunch-supplier', 'client-lunches', 'Lunch with supplier', '1', '46.80', '2026-11-06', '#expense-lunch-supplier')
	]);

	// Two hundred expenses under five categories and two sub-categories each, to draw a long tree.
	const large = $derived.by<TreeRow[]>(() => {
		const rows: TreeRow[] = [];
		for (let category = 1; category <= 5; category++) {
			rows.push(parent(`cat-${category}`, null, `Category ${category}`));
			for (let sub = 1; sub <= 2; sub++) {
				const subId = `cat-${category}-sub-${sub}`;
				rows.push(parent(subId, `cat-${category}`, `Sub-category ${sub}`));
				for (let expense = 1; expense <= 20; expense++) {
					rows.push(
						leaf(`${subId}-e${expense}`, subId, `Expense ${expense}`, '1', `${expense}.${category}${sub}`, '2026-11-01')
					);
				}
			}
		}
		return rows;
	});

	// The same report without drill links, so the drill button draws.
	const unlinked = $derived<TreeRow[]>(report.map((row) => ({ ...row, drillHref: undefined })));
	const expandedReport = $derived(expandAll(report));
	const expandedLarge = $derived(expandAll(large));

	// A cycle is refused by the item's validation; the route shows the error state for such data.
	const cyclic: TreeRow[] = [
		{ id: 'a', parentId: 'b', cells: { line: 'Cycle A', items: null, amount: null, spentOn: null } },
		{ id: 'b', parentId: 'a', cells: { line: 'Cycle B', items: null, amount: null, spentOn: null } }
	];

	function stateOf(rows: readonly TreeRow[]): ReportTreeState {
		try {
			validateTree(rows);
			return 'ready';
		} catch {
			return 'error';
		}
	}

	const cyclicState = stateOf(cyclic);
</script>

<div class="space-y-6">
	<ReportTree columns={columns} rows={report} labels={labels} entryFormats={formats} />
	<ReportTree
		columns={columns}
		rows={unlinked}
		expanded={expandedReport}
		labels={labels}
		entryFormats={formats}
		onDrill={(row) => (opened = row.cells.line ?? row.id)}
	/>
	<ReportTree columns={columns} rows={large} expanded={expandedLarge} labels={labels} entryFormats={formats} />
	<ReportTree columns={columns} rows={[]} labels={labels} entryFormats={formats} />
	<ReportTree columns={columns} rows={report} state="loading" labels={labels} entryFormats={formats} />
	<ReportTree columns={columns} rows={report} state="error" labels={labels} entryFormats={formats} />
	<ReportTree columns={columns} rows={cyclic} state={cyclicState} labels={labels} entryFormats={formats} />
	{#if opened !== ''}
		<p class="text-sm" aria-live="polite">Drill pressed on {opened}.</p>
	{/if}
</div>
