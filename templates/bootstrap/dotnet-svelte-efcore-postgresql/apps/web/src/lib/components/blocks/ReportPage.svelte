<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { FormFieldsLabels } from './FormFields.svelte';
	import type { PeriodPickerPreset, PeriodPickerValue } from './PeriodPicker.svelte';
	import { comparisonOf, isSamePeriod, type ComparisonKind, type Period } from './period-helpers.js';
	import type { ReportTreeColumn } from './ReportTree.svelte';
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { FormField, FormValues, ReportContractEntry, TemplateCommand, TemplateState } from './template-helpers.js';
	import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';
	import {
		initialPickerOf,
		periodFromValues,
		presetOf,
		treeOf,
		type ReportPeriod,
		type ReportRow,
		type ReportTreeConfig
	} from './report-page-helpers.js';

	export type { ReportPeriod, ReportRow, ReportTreeConfig } from './report-page-helpers.js';

	// The part of a report screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface ReportContract {
		report: {
			parameters: readonly FormField[];
			columns: readonly { name: string; kind: DataTableColumnKind }[];
			exports: readonly string[];
		};
		// Every qualifying report query in record order; the first entry is also report.
		reports?: readonly ReportContractEntry[];
	}

	export interface ReportEntryFormats {
		money: MoneyPattern;
		moment: MomentPattern;
		locale?: string | undefined;
	}

	export interface ReportPageLabels {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		// Header text by column name.
		columns: Record<string, string>;
		// Label and text of each parameter, keyed by field name.
		fields: FormFieldsLabels;
		apply: string;
		// The applied parameters, stated once above the results.
		applied: (values: FormValues) => string;
		resultsTitle: string;
		// The label of the totals row, drawn only under the foot-totals money pattern.
		totals: string;
		zone: (zone: string) => string;
		// The text of each export button, by use case id.
		exports: Record<string, string>;
		states: Partial<Record<TemplateState, { title: string; description?: string }>>;
		// Text of the retry button of the error state.
		retry?: string | undefined;
	}

	// What Apply ran with besides the parameters: the comparison period, or null for none.
	export interface ReportApplied {
		comparison: Period | null;
	}

	const DEFAULT_PRESETS: readonly PeriodPickerPreset[] = ['month', 'quarter', 'fiscal-year', 'year', 'custom'];
	const COMPARISONS: readonly ComparisonKind[] = ['previous-period', 'same-period-last-year'];

</script>

<script lang="ts">
	import { untrack, type Snippet } from 'svelte';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import DataTable from './DataTable.svelte';
	import EmptyState from './EmptyState.svelte';
	import FormFields from './FormFields.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import PeriodPicker from './PeriodPicker.svelte';
	import ReportTree from './ReportTree.svelte';
	import Section from './Section.svelte';
	import Stack from './Stack.svelte';
	import { computeSummaryCells, type DataTableColumn, type DataTableColumnPriority } from './table-helpers.js';
	import { draftChanged, readForcedState, type TemplateState as State } from './template-helpers.js';
	import { cellTextOf, formatMoney, moneyToneOf, sharedCurrencyOf, tableZoneOf } from './value-format.js';

	let {
		contract,
		entryFormats,
		labels,
		rows,
		values = $bindable({}),
		errors = {},
		options = {},
		state: stateProp = 'ready',
		commands = [],
		exportLinks = [],
		period = undefined,
		tree = undefined,
		onApply,
		onExport = undefined,
		onRetry = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		sections = undefined,
		summary = undefined,
		class: className = ''
	}: {
		contract: ReportContract;
		entryFormats: ReportEntryFormats;
		labels: ReportPageLabels;
		rows: readonly ReportRow[];
		// The parameters as the user has them. Apply takes them into the report.
		values?: FormValues;
		errors?: Record<string, string>;
		options?: Record<string, readonly ComboboxOption[]> | undefined;
		state?: State | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		// Download links the route adds, for an export the record does not name as a command.
		exportLinks?: readonly TemplateCommand[] | undefined;
		// Draws the two named date parameters with the period picker instead of date fields.
		period?: ReportPeriod | undefined;
		// Draws the results as a tree instead of a table.
		tree?: ReportTreeConfig | undefined;
		onApply: (values: FormValues, applied: ReportApplied) => void;
		onExport?: ((useCaseId: string) => void) | undefined;
		// Runs when the reader presses the retry button of the error state. No button is drawn without it.
		onRetry?: (() => void) | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		// Charts and breakdowns the route passes, drawn after the results.
		sections?: Snippet | undefined;
		// Charts or figures the route passes, drawn between the parameters and the results. Drawn in the ready state only.
		summary?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	// The picker holds the period of the two date parameters. A route that gives neither field gets the month around the anchor.
	let picker = $state<PeriodPickerValue>(
		untrack(() =>
			period === undefined
				? { period: { from: '', to: '' }, preset: 'custom', comparison: null }
				: initialPickerOf(values, period)
		)
	);
	untrack(() => {
		if (period !== undefined && periodFromValues(values, period.fromField, period.toField) === null) {
			values = { ...values, [period.fromField]: picker.period.from, [period.toField]: picker.period.to };
		}
	});

	// The parameters the report last ran with. Apply is enabled only when the draft differs from them.
	let applied = $state<FormValues>(untrack(() => $state.snapshot(values) as FormValues));
	let appliedComparison = $state<ComparisonKind | null>(untrack(() => picker.comparison));
	const comparisonDirty = $derived(period !== undefined && picker.comparison !== appliedComparison);
	const dirty = $derived(draftChanged(applied, values) || comparisonDirty);

	// The parameters that draw as form fields: the period's two dates are drawn by the picker.
	const parameters = $derived(contract.report.parameters);
	const formParameters = $derived(
		period === undefined
			? parameters
			: parameters.filter((field) => field.name !== period.fromField && field.name !== period.toField)
	);

	// A route that changes the two date fields moves the picker to the same period.
	$effect(() => {
		if (period === undefined) return;
		const config = period;
		const next = periodFromValues(values, config.fromField, config.toField);
		untrack(() => {
			if (next === null || isSamePeriod(next, picker.period)) return;
			picker = {
				period: next,
				preset: presetOf(next, config.anchor, config.fiscalYearStartMonth ?? 1),
				comparison: picker.comparison
			};
		});
	});

	// A change in the picker writes the two date fields. Apply is what runs the report.
	function pickPeriod(next: PeriodPickerValue): void {
		if (period === undefined) return;
		values = { ...values, [period.fromField]: next.period.from, [period.toField]: next.period.to };
	}

	// The states this template draws. A forced state from the address is honored only when it is one of them.
	const drawable: readonly State[] = ['ready', 'loading', 'empty', 'refused', 'error', 'forbidden'];
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});

	// The tree rows, and the fault that makes the page draw its error state instead of a blank table.
	const treeColumns = $derived.by<ReportTreeColumn[]>(() => {
		if (tree === undefined) return [];
		const labelName = tree.labelColumn;
		const ordered = [...contract.report.columns].sort(
			(a, b) => Number(b.name === labelName) - Number(a.name === labelName)
		);
		return ordered.map((column) => ({
			id: column.name,
			header: labels.columns[column.name] ?? column.name,
			kind: column.kind,
			currency: column.kind === 'money' && tree !== undefined ? tree.currency : undefined
		}));
	});
	const treeCheck = $derived(tree === undefined ? null : treeOf(rows, tree, treeColumns));
	const fault = $derived(treeCheck?.fault ?? null);

	const requested = $derived<State>(forced ?? stateProp);
	const shown = $derived<State>(fault !== null && requested === 'ready' ? 'error' : requested);
	const frameState = $derived<PageFrameState>(
		shown === 'error' || shown === 'forbidden' || shown === 'signedOut' || shown === 'noBusiness'
			? shown
			: 'ready',
	);
	const guardCopy = $derived(
		shown === 'signedOut'
			? labels.states.signedOut
			: shown === 'noBusiness'
				? labels.states.noBusiness
				: labels.states.forbidden,
	);
	const busy = $derived(shown === 'loading');

	function copyFor(token: State): { title: string; description?: string } {
		return labels.states[token] ?? { title: labels.title };
	}

	function apply(event: SubmitEvent): void {
		event.preventDefault();
		if (!dirty || busy) return;
		const next = $state.snapshot(values) as FormValues;
		applied = next;
		appliedComparison = picker.comparison;
		const comparison =
			period !== undefined && picker.comparison !== null ? comparisonOf(picker.period, picker.comparison) : null;
		onApply(next, { comparison });
	}

	// Columns: the kind fixes the cell. A money or quantity column sums exactly into the totals row at the foot.
	// The first column names the row, and amounts and statuses stay visible at phone width; ids and other text yield first.
	function priorityOf(kind: DataTableColumnKind, first: boolean): DataTableColumnPriority {
		if (first || kind === 'money' || kind === 'quantity' || kind === 'status') return 'primary';
		return kind === 'id' ? 'optional' : 'secondary';
	}
	const dateTimeNames = $derived(contract.report.columns.filter((column) => column.kind === 'date-time').map((column) => column.name));

	function amountText(value: TemplateValue | undefined): string {
		return typeof value === 'object' && value !== null ? value.amount : '0';
	}

	function quantityText(value: TemplateValue | undefined): string {
		return typeof value === 'string' ? value : '0';
	}

	function summaryOf(column: { name: string; kind: DataTableColumnKind }): Pick<DataTableColumn<ReportRow>, 'summaryValue' | 'summaryFormat'> {
		if (column.kind === 'quantity') return { summaryValue: (row) => quantityText(row[column.name]) };
		if (column.kind !== 'money') return {};
		const currency = sharedCurrencyOf(rows.map((row) => row[column.name]));
		if (currency === null) return {};
		return {
			summaryValue: (row) => amountText(row[column.name]),
			summaryFormat: (total) => formatMoney(total, currency, entryFormats.money, entryFormats.locale)
		};
	}

	const columns = $derived<DataTableColumn<ReportRow>[]>(
		contract.report.columns.map((column, index) => {
			const base = {
				id: column.name,
				header: labels.columns[column.name] ?? column.name,
				kind: column.kind,
				priority: priorityOf(column.kind, index === 0),
				...summaryOf(column)
			};
			return {
				...base,
				accessor: (row: ReportRow) => cellTextOf(column.kind, row[column.name], entryFormats),
				cell: column.kind === 'money' ? moneyCell : undefined
			};
		})
	);

	const summaryCells = $derived(busy ? [] : computeSummaryCells(rows, columns));
	const zone = $derived(tableZoneOf(rows, dateTimeNames, entryFormats.moment));
</script>

{#snippet moneyCell(row: ReportRow, columnId: string)}
	{@const value = row[columnId]}
	<span
		class={typeof value === 'object' && value !== null && moneyToneOf(value.amount, entryFormats.money) === 'negative'
			? 'text-destructive'
			: undefined}>{cellTextOf('money', value, entryFormats)}</span
	>
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		documentTitle={labels.documentTitle}
		description={labels.description}
		state={frameState}
		errorTitle={labels.states.error?.title}
		errorMessage={fault ?? labels.states.error?.description ?? null}
		{onRetry}
		retryLabel={labels.retry}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		guardActionHref={guardActionHref}
		guardActionLabel={guardActionLabel}
	>
		{#snippet actions()}
			{#each commands as command (command.id)}
				<Button
					variant={command.primary ? 'default' : 'outline'}
					href={command.href}
					onclick={command.onclick}
					disabled={command.disabled}
					data-command={command.id}>{command.label}</Button
				>
			{/each}
			{#if contract.report.exports.length > 0 || exportLinks.length > 0}
				<div data-region="exports" class="flex flex-wrap items-center gap-2 print:hidden">
					{#each contract.report.exports as useCaseId (useCaseId)}
						<Button variant="outline" onclick={() => onExport?.(useCaseId)} data-command={useCaseId}
							>{labels.exports[useCaseId] ?? useCaseId}</Button
						>
					{/each}
					{#each exportLinks as link (link.id)}
						<Button variant="outline" href={link.href} data-command={link.id}>{link.label}</Button>
					{/each}
				</div>
			{/if}
		{/snippet}

		<Stack gap="section">
			{#if parameters.length > 0}
				<div data-region="parameters" class="print:hidden">
					<form class="flex flex-wrap items-end gap-3" onsubmit={apply}>
						{#if period !== undefined}
							<PeriodPicker
								class="w-full"
								bind:value={picker}
								anchor={period.anchor}
								fiscalYearStartMonth={period.fiscalYearStartMonth ?? 1}
								presets={period.presets ?? DEFAULT_PRESETS}
								comparisons={period.comparison === true ? COMPARISONS : []}
								labels={period.labels}
								disabled={busy}
								onChange={pickPeriod}
							/>
						{/if}
						<FormFields
							class="flex-row flex-wrap items-end"
							fields={formParameters}
							bind:values
							{errors}
							labels={labels.fields}
							{options}
							{entryFormats}
							disabled={busy}
							idPrefix="parameter-"
						/>
						<Button type="submit" disabled={!dirty || busy}>{labels.apply}</Button>
					</form>
				</div>
			{/if}

			{#if summary !== undefined && shown === 'ready'}
				<div data-region="summary">
					{@render summary()}
				</div>
			{/if}

			<div data-region="sections">
				<Stack gap="section">
					{#if shown === 'refused'}
						<Alert.Root variant="destructive">
							<Alert.Title>{copyFor('refused').title}</Alert.Title>
							{#if copyFor('refused').description !== undefined}
								<Alert.Description>{copyFor('refused').description}</Alert.Description>
							{/if}
						</Alert.Root>
					{:else if shown === 'empty'}
						<EmptyState kind="no-results" title={copyFor('empty').title} description={copyFor('empty').description} />
					{:else}
						<Section title={labels.resultsTitle}>
							<Stack gap="group">
								<p class="text-sm text-muted-foreground">{labels.applied(applied)}</p>
								{#if zone !== null}
									<p class="text-sm text-muted-foreground">{labels.zone(zone)}</p>
								{/if}
								<div data-region="results" class="print:overflow-visible">
									{#if tree !== undefined && treeCheck !== null}
										<ReportTree
											columns={treeColumns}
											rows={busy ? [] : treeCheck.rows}
											state={busy ? 'loading' : 'ready'}
											expanded={tree.expanded}
											totals={tree.totals}
											{entryFormats}
											locale={entryFormats.locale}
											labels={tree.labels}
										/>
									{:else}
										<DataTable
											rows={busy ? [] : rows}
											{columns}
											loading={busy}
											caption={labels.resultsTitle}
											{summaryCells}
											summaryLabel={labels.totals}
											emptyTitle={copyFor('empty').title}
											emptyDescription={copyFor('empty').description}
										/>
									{/if}
								</div>
							</Stack>
						</Section>
						{#if sections !== undefined}
							{@render sections()}
						{/if}
					{/if}
				</Stack>
			</div>
		</Stack>
	</PageFrame>
</div>
