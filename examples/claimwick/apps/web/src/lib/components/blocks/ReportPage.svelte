<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { FormFieldsLabels } from './FormFields.svelte';
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { FormField, FormValues, TemplateCommand, TemplateState } from './template-helpers.js';
	import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';

	export type ReportRow = Record<string, TemplateValue>;

	// The part of a report screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface ReportContract {
		report: {
			parameters: readonly FormField[];
			columns: readonly { name: string; kind: DataTableColumnKind }[];
			exports: readonly string[];
		};
	}

	export interface ReportEntryFormats {
		money: MoneyPattern;
		moment: MomentPattern;
	}

	export interface ReportPageLabels {
		title: string;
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
	}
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
		onApply,
		onExport = undefined,
		sections = undefined,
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
		onApply: (values: FormValues) => void;
		onExport?: ((useCaseId: string) => void) | undefined;
		// Charts and breakdowns the route passes, drawn after the results.
		sections?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	// The parameters the report last ran with. Apply is enabled only when the draft differs from them.
	let applied = $state<FormValues>(untrack(() => $state.snapshot(values) as FormValues));
	const dirty = $derived(draftChanged(applied, values));

	// The states this template draws. A forced state from the address is honored only when it is one of them.
	const drawable: readonly State[] = ['ready', 'loading', 'empty', 'refused', 'error', 'forbidden'];
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<State>(forced ?? stateProp);
	const frameState = $derived<PageFrameState>(shown === 'error' || shown === 'forbidden' ? shown : 'ready');
	const parameters = $derived(contract.report.parameters);
	const busy = $derived(shown === 'loading');

	function copyFor(token: State): { title: string; description?: string } {
		return labels.states[token] ?? { title: labels.title };
	}

	function apply(event: SubmitEvent): void {
		event.preventDefault();
		if (!dirty || busy) return;
		const next = $state.snapshot(values) as FormValues;
		applied = next;
		onApply(next);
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
			summaryFormat: (total) => formatMoney(total, currency, entryFormats.money)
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
		description={labels.description}
		state={frameState}
		errorTitle={labels.states.error?.title}
		errorMessage={labels.states.error?.description ?? null}
		guardTitle={labels.states.forbidden?.title}
		guardDescription={labels.states.forbidden?.description}
	>
		{#snippet actions()}
			{#each commands as command (command.id)}
				<Button
					variant={command.primary ? 'default' : 'outline'}
					href={command.href}
					onclick={command.onclick}
					data-command={command.id}>{command.label}</Button
				>
			{/each}
			{#if contract.report.exports.length > 0 || exportLinks.length > 0}
				<div data-region="exports" class="flex flex-wrap items-center gap-2">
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
				<div data-region="parameters">
					<form class="flex flex-wrap items-end gap-3" onsubmit={apply}>
						<FormFields
							class="flex-row flex-wrap items-end"
							fields={parameters}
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
								<div data-region="results">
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
