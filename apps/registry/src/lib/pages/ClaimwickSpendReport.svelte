<script lang="ts">
	import ReportPage, {
		type ReportContract,
		type ReportPageLabels,
		type ReportRow,
		type ReportTreeConfig
	} from '#blocks/ReportPage.svelte';
	import type { ReportTreeLabels } from '#blocks/ReportTree.svelte';
	import type { TemplateState } from '#blocks/template-helpers.js';
	import { SEED_CURRENCY, SEED_EXPENSES, fromCents, toCents } from './seed.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	// The sub-category of each approved expense. The seed names a category only, so the
	// sub-category is a Claimwick expense-product grouping that the report adds beneath it.
	const SUBCATEGORIES: Record<string, { id: string; label: string }> = {
		'exp-001': { id: 'client-meals', label: 'Client meals' },
		'exp-007': { id: 'team-meals', label: 'Team meals' },
		'exp-005': { id: 'conferences', label: 'Conferences' }
	};

	interface Node {
		rowId: string;
		parentId: string | null;
		label: string;
		lines: number;
		cents: number;
		expenseId: string | null;
	}

	// The tree of approved spend: each category holds its sub-categories, and each sub-category holds
	// its expenses. A parent's count and amount are the sums of the expenses under it, in whole cents.
	const nodes = new Map<string, Node>();
	function addToGroup(id: string, parentId: string | null, label: string, cents: number): void {
		const node = nodes.get(id) ?? { rowId: id, parentId, label, lines: 0, cents: 0, expenseId: null };
		node.lines += 1;
		node.cents += cents;
		nodes.set(id, node);
	}
	for (const expense of SEED_EXPENSES.filter((item) => item.status === 'Approved')) {
		const cents = toCents(expense.amount);
		const categoryId = `category-${expense.category.toLowerCase()}`;
		const sub = SUBCATEGORIES[expense.id] ?? { id: 'uncategorized', label: 'Uncategorized' };
		addToGroup(categoryId, null, expense.category, cents);
		addToGroup(sub.id, categoryId, sub.label, cents);
		nodes.set(expense.id, {
			rowId: expense.id,
			parentId: sub.id,
			label: expense.title,
			lines: 1,
			cents,
			expenseId: expense.id
		});
	}

	const rows: ReportRow[] = [...nodes.values()].map((node) => ({
		rowId: node.rowId,
		parentId: node.parentId,
		label: node.label,
		lines: String(node.lines),
		amount: { amount: fromCents(node.cents), currency: SEED_CURRENCY },
		expenseId: node.expenseId
	}));

	const contract: ReportContract = {
		report: {
			parameters: [],
			columns: [
				{ name: 'label', kind: 'text' },
				{ name: 'lines', kind: 'quantity' },
				{ name: 'amount', kind: 'money' }
			],
			exports: []
		}
	};

	const labels: ReportPageLabels = {
		title: 'Reimbursed spend by category',
		description: 'Approved expenses, grouped by category, then sub-category, then expense.',
		columns: { label: 'Category, sub-category or expense', lines: 'Expenses', amount: 'Amount' },
		fields: {},
		apply: 'Apply',
		applied: () => 'All reimbursed expenses, grouped by category.',
		resultsTitle: 'Categories',
		totals: 'Total',
		zone: (zone) => `Times in ${zone}`,
		exports: {},
		states: {
			empty: {
				title: 'No expenses were reimbursed',
				description: 'Reimbursed spend appears here once the payout batch has run.'
			},
			error: {
				title: 'The report could not be loaded',
				description: 'Reload the page to try again.'
			}
		}
	};

	const treeLabels: ReportTreeLabels = {
		caption: 'Reimbursed spend by category',
		expand: (rowLabel) => `Expand ${rowLabel}`,
		collapse: (rowLabel) => `Collapse ${rowLabel}`,
		drill: (rowLabel) => `Open the expense ${rowLabel}`,
		drillText: 'Open',
		actions: 'Actions',
		expandAll: 'Expand all',
		collapseAll: 'Collapse all',
		total: 'Total',
		noAmount: 'No amount',
		loading: 'Loading the spend report',
		empty: 'No reimbursed expenses in this period.',
		error: 'The spend report could not be loaded.'
	};

	// The categories and sub-categories open, so the gallery draws the three levels.
	const tree: ReportTreeConfig = {
		parentKey: 'parentId',
		labelColumn: 'label',
		idKey: 'rowId',
		currency: SEED_CURRENCY,
		drillHref: (row: ReportRow) => (typeof row.expenseId === 'string' ? `#expenses/${row.expenseId}` : undefined),
		expanded: new Set(['category-meals', 'category-training', 'client-meals', 'team-meals', 'conferences']),
		labels: treeLabels
	};

	// The empty and error states have no rows; the ready state reads the seed.
	const drawn = $derived<TemplateState>(stateProp);
	const shownRows = $derived<readonly ReportRow[]>(drawn === 'empty' || drawn === 'error' ? [] : rows);
</script>

<ReportPage
	{contract}
	entryFormats={{ money: 'code-and-the-currency-s-own-decimals', moment: 'one-form-per-table-with-the-zone-stated-once' }}
	{labels}
	rows={shownRows}
	state={drawn}
	{tree}
	onApply={() => undefined}
/>
