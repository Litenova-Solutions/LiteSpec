<script lang="ts">
	import HomePage, {
		type HomeContract,
		type HomeEntryFormats,
		type HomeFigure,
		type HomePageLabels
	} from '#blocks/HomePage.svelte';
	import type { AttentionChipItem } from '#blocks/AttentionChips.svelte';
	import type { QueueListSection } from '#blocks/QueueList.svelte';
	import Sparkline, { type SparklineLabels } from '#blocks/Sparkline.svelte';
	import type { TrendWord } from '#blocks/chart-recipe-helpers.js';
	import type { TemplateCommand } from '#blocks/template-helpers.js';
	import { formatMoney } from '#blocks/value-format.js';
	import { SEED_CURRENCY, SEED_EXPENSES, totalsOf, type SeedExpense } from './seed.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const MONEY = 'code-and-the-currency-s-own-decimals' as const;

	const contract: HomeContract = { states: ['empty', 'error'] };
	const entryFormats: HomeEntryFormats = {
		money: MONEY,
		moment: 'one-form-per-table-with-the-zone-stated-once'
	};

	const labels: HomePageLabels = {
		title: 'Home',
		description: 'Expenses you claimed, and what needs you first.',
		attention: 'Items needing attention',
		queues: 'Waiting for a decision',
		retry: 'Try again',
		states: {
			empty: {
				title: 'No expenses yet',
				description: 'Expenses you claim appear here once you add them.'
			},
			error: {
				title: 'The overview could not be loaded',
				description: 'Reload the page to try again.'
			},
			forbidden: {
				title: 'Not available',
				description: 'You cannot see the expenses of this account.',
				action: 'Back to home'
			}
		}
	};

	const commands: TemplateCommand[] = [{ id: 'new-expense', label: 'New expense', href: '#new-expense', primary: true }];

	// The empty state has no expenses; the other states read the seed.
	const source = $derived<readonly SeedExpense[]>(stateProp === 'empty' || stateProp === 'error' ? [] : SEED_EXPENSES);
	const totals = $derived(totalsOf(source));
	const open = $derived(source.filter((expense) => expense.status === 'Draft' || expense.status === 'Submitted').length);
	const refused = $derived(source.filter((expense) => expense.status === 'Returned').length);
	const waiting = $derived(source.filter((expense) => expense.status === 'Submitted'));

	const attention = $derived<AttentionChipItem[]>(
		waiting.length > 0
			? [{ id: 'waiting', label: 'Expenses waiting for a decision', countText: String(waiting.length), href: '#expenses', tone: 'caution' }]
			: []
	);

	const figures = $derived<HomeFigure[]>([
		{
			label: 'Open expenses',
			value: String(open),
			kind: 'quantity',
			hint: 'Drafts and submitted expenses'
		},
		{
			label: 'Waiting for a decision',
			value: { amount: totals.awaiting, currency: SEED_CURRENCY },
			kind: 'money'
		},
		{ label: 'Refused this month', value: String(refused), kind: 'quantity' }
	]);

	// The expenses submitted in each of the last eight weeks, oldest first, beside the open expenses.
	const weeklySubmitted = [3, 4, 2, 5, 6, 5, 7, 9];
	const trendWords: Record<TrendWord, string> = { up: 'rising', down: 'falling', flat: 'steady' };
	const sparklineLabels: SparklineLabels = {
		summary: (first, last, trend) => `Submitted per week: first ${first}, last ${last}, ${trendWords[trend]}`,
		loading: 'Loading the trend',
		empty: 'No weekly figures'
	};

	// The oldest expenses that wait for a decision come first, as the seed lists them by date.
	const queues = $derived<QueueListSection[]>(
		waiting.length > 0
			? [
					{
						id: 'waiting',
						label: 'Oldest first',
						items: waiting.map((expense) => ({
							id: expense.id,
							kindLabel: 'Expense',
							title: expense.title,
							subtitle: expense.category,
							meta: expense.date,
							amountText: formatMoney(expense.amount, SEED_CURRENCY, MONEY),
							status: { label: 'Submitted', tone: 'info' },
							href: `#${expense.id}`
						}))
					}
				]
			: []
	);
</script>

<HomePage
	{contract}
	{entryFormats}
	{labels}
	state={stateProp}
	{commands}
	{attention}
	{figures}
	figure={weeklyTrend}
	{queues}
/>

{#snippet weeklyTrend(figure: HomeFigure)}
	{#if figure.label === 'Open expenses'}
		<Sparkline values={weeklySubmitted} formatValue={(value) => String(value)} labels={sparklineLabels} />
	{/if}
{/snippet}
