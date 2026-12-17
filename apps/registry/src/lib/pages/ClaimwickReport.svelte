<script lang="ts">
	import ReportPage, {
		type ReportContract,
		type ReportPageLabels,
		type ReportPeriod,
		type ReportRow
	} from '#blocks/ReportPage.svelte';
	import Cluster from '#blocks/Cluster.svelte';
	import Sparkline, { type SparklineLabels } from '#blocks/Sparkline.svelte';
	import Stack from '#blocks/Stack.svelte';
	import TimeSeriesChart, { type TimeSeriesChartLabels } from '#blocks/TimeSeriesChart.svelte';
	import type { TimePoint, TrendWord } from '#blocks/chart-recipe-helpers.js';
	import type { PeriodPickerLabels } from '#blocks/PeriodPicker.svelte';
	import type { FormValue, FormValues, TemplateCommand, TemplateState } from '#blocks/template-helpers.js';
	import { formatAmountText } from '#lib/catalog.js';
	import { PREVIOUS_MONTH_TOTALS, SEED_CURRENCY, SEED_EXPENSES, toCents } from './seed.js';
	import type { GalleryState } from './gallery.js';

	let { state: stateProp = 'ready' }: { state?: GalleryState } = $props();

	const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

	// The seed holds each day as "3 Nov 2026". A reimbursement is posted at ten in the morning, UTC+01:00.
	function postedAt(day: string): string {
		const [dayOfMonth = '1', month = 'Jan', year = '2026'] = day.split(' ');
		const monthNumber = String(MONTHS.indexOf(month) + 1).padStart(2, '0');
		return `${year}-${monthNumber}-${dayOfMonth.padStart(2, '0')}T10:00:00+01:00`;
	}

	// The reimbursed expenses are the approved seed expenses. The record keeps the amount as a
	// decimal and the currency as text, so the amount is a quantity column beside its currency.
	// The report lists them newest first.
	const rows: ReportRow[] = SEED_EXPENSES.filter((expense) => expense.status === 'Approved')
		.map((expense, index) => ({
			expenseId: expense.id,
			employeeId: `emp-${String(10 + index)}`,
			amount: expense.amount,
			currency: SEED_CURRENCY,
			reimbursedAt: postedAt(expense.date)
		}))
		.reverse();

	// The months of the chart: five earlier months of reimbursed totals, one month with no payout (a gap in
	// the line, never a zero), and the seed's month, from the approved expenses. Money is a number on the chart.
	const approvedCents = SEED_EXPENSES.filter((expense) => expense.status === 'Approved').reduce(
		(sum, expense) => sum + toCents(expense.amount),
		0
	);
	const monthly: TimePoint[] = [
		{ date: '2026-06-01', values: { reimbursed: 412.8 } },
		{ date: '2026-07-01', values: { reimbursed: 538.2 } },
		{ date: '2026-08-01', values: null },
		{ date: '2026-09-01', values: { reimbursed: 689.45 } },
		{ date: '2026-10-01', values: { reimbursed: toCents(PREVIOUS_MONTH_TOTALS.approved) / 100 } },
		{ date: '2026-11-01', values: { reimbursed: approvedCents / 100 } }
	];
	// A month with no payout is left out of the trend, as it is a gap on the chart.
	const reimbursedValues = monthly.flatMap((point) => (point.values?.reimbursed === undefined ? [] : [point.values.reimbursed]));

	const amountText = (value: number) => formatAmountText('en', value);
	const dayFormat = new Intl.DateTimeFormat('en', { dateStyle: 'medium', timeZone: 'UTC' });
	const monthTick = new Intl.DateTimeFormat('en', { month: 'short', year: 'numeric', timeZone: 'UTC' });
	const formatTick = (date: string) => monthTick.format(new Date(`${date}T00:00:00Z`));

	const trendWords: Record<TrendWord, string> = { up: 'rising', down: 'falling', flat: 'flat' };

	const chartLabels: TimeSeriesChartLabels = {
		chartView: 'Chart',
		tableView: 'Table',
		viewGroup: 'Chart or table',
		dateHeader: 'Month',
		noValue: '-',
		loading: 'Loading reimbursed totals',
		empty: 'No reimbursed totals yet',
		errorTitle: 'Reimbursed totals did not load',
		retry: 'Try again'
	};

	const sparkLabels: SparklineLabels = {
		summary: (first: string, last: string, trend: TrendWord) => `First ${first}, last ${last}, ${trendWords[trend]}`,
		loading: 'Loading the trend',
		empty: 'No trend yet'
	};

	const periodLabels: PeriodPickerLabels = {
		legend: 'Report period',
		presets: { month: 'Month', quarter: 'Quarter', 'fiscal-year': 'Fiscal year', year: 'Year', custom: 'Custom' },
		previous: 'Step back one period',
		next: 'Step forward one period',
		periodText: (period) => `${dayFormat.format(new Date(`${period.from}T00:00:00Z`))} to ${dayFormat.format(new Date(`${period.to}T00:00:00Z`))}`,
		comparison: 'Compare with',
		comparisons: { none: 'No comparison', 'previous-period': 'Previous period', 'same-period-last-year': 'Same period last year' },
		comparisonText: (period, kind) =>
			`Compared with ${dayFormat.format(new Date(`${period.from}T00:00:00Z`))} to ${dayFormat.format(new Date(`${period.to}T00:00:00Z`))}, ${kind === 'previous-period' ? 'previous period' : 'same period last year'}`,
		custom: {
			label: 'Custom period',
			startLabel: 'Period start',
			endLabel: 'Period end',
			calendarLabel: 'Open period calendar',
			clearLabel: 'Clear custom period',
			rangeErrorLabel: 'The end date comes before the start date.',
			invalidLabel: 'Enter a valid period.',
			applyLabel: 'Apply',
			cancelLabel: 'Cancel'
		}
	};

	// The report runs on the Claimwick fiscal calendar, which starts in January, and the month
	// around the anchor is the default period. The seed's expenses all fall in that month.
	const period: ReportPeriod = {
		fromField: 'from',
		toField: 'to',
		anchor: '2026-11-15',
		fiscalYearStartMonth: 1,
		comparison: true,
		labels: periodLabels
	};

	const contract: ReportContract = {
		report: {
			parameters: [
				{ name: 'from', kind: 'date', required: true },
				{ name: 'to', kind: 'date', required: true }
			],
			columns: [
				{ name: 'expenseId', kind: 'id' },
				{ name: 'employeeId', kind: 'id' },
				{ name: 'amount', kind: 'quantity' },
				{ name: 'currency', kind: 'text' },
				{ name: 'reimbursedAt', kind: 'date-time' }
			],
			exports: []
		}
	};

	function dayOf(value: FormValue | undefined): string {
		return typeof value === 'string' && value !== '' ? dayFormat.format(new Date(`${value}T00:00:00Z`)) : '';
	}

	const labels: ReportPageLabels = {
		title: 'Reimbursed expenses',
		description: 'Expenses paid out, with the employee each one was paid to.',
		columns: {
			expenseId: 'Expense',
			employeeId: 'Employee',
			amount: 'Amount',
			currency: 'Currency',
			reimbursedAt: 'Reimbursed'
		},
		fields: {},
		apply: 'Apply',
		applied: (values: FormValues) => `Reimbursed expenses from ${dayOf(values.from)} to ${dayOf(values.to)}, newest first.`,
		resultsTitle: 'Reimbursed expenses',
		totals: 'Total',
		zone: (zone) => `Times in ${zone}`,
		exports: {},
		states: {
			empty: {
				title: 'No expenses were reimbursed',
				description: 'Reimbursed expenses appear here once the payout batch has run.'
			},
			error: {
				title: 'The report could not be loaded',
				description: 'Reload the page to try again.'
			}
		}
	};

	const exportLinks: TemplateCommand[] = [
		{ id: 'use-case/spending.export-expenses', label: 'Export expenses', href: '#export-expenses' }
	];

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
	{exportLinks}
	{period}
	onApply={() => undefined}
>
	{#snippet summary()}
		<Stack gap="section">
			<TimeSeriesChart
				title="Reimbursed per month"
				description="Approved expenses paid out each month. August had no payout, so the line breaks there."
				series={[{ key: 'reimbursed', label: 'Reimbursed' }]}
				points={monthly}
				gapPolicy="break"
				{formatTick}
				formatValue={amountText}
				locale="en"
				labels={chartLabels}
			/>
			<Cluster gap="group">
				<span class="text-sm text-muted-foreground">Trend since June</span>
				<Sparkline values={reimbursedValues} formatValue={amountText} labels={sparkLabels} />
			</Cluster>
		</Stack>
	{/snippet}
</ReportPage>
