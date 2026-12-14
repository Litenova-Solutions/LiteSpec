<script lang="ts" module>
	import type { ComboboxOption } from './Combobox.svelte';
	import type { DateTimeFieldConfig, FormFieldsLabels, FormFieldLineItems, FormFieldUpload } from './FormFields.svelte';
	import type { UnsavedChangesLabels } from './UnsavedChangesGuard.svelte';
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { StatusTone } from './status-tone.js';
	import type { FormField, FormValues, TemplateCommand, TemplateState, WorkbenchModeEntry } from './template-helpers.js';
	import { tabCountText, type UnderlineTabItem } from './workflow-helpers.js';
	import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';

	// One record: the value of each fact name the read query returns.
	export type WorkbenchRecord = Record<string, TemplateValue>;

	export type { WorkbenchModeEntry };

	// The part of a workbench screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough. `facts` is present only when
	// the screen reads one record; a decisions-only workbench omits it.
	export interface WorkbenchContract {
		workbench: {
			facts?: readonly { name: string; kind: DataTableColumnKind }[];
			// One decision per command the screen offers, in record order.
			decisions: readonly { command: string; fields: readonly FormField[] }[];
			modes?: readonly WorkbenchModeEntry[];
		};
		states: readonly TemplateState[];
	}

	export interface WorkbenchEntryFormats {
		money: MoneyPattern;
		moment: MomentPattern;
	}

	export interface WorkbenchDecisionLabels {
		// The choice text of the decision and the text of its button.
		label: string;
		// What the decision does, in one sentence.
		sentence: string;
		// Asks before a decision with no fields runs. A decision with fields runs when its draft passes.
		confirm?: { title: string; description: string; cancel: string };
	}

	export interface WorkbenchPageLabels {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		back?: string;
		// Accessible name of the mode toggle group.
		modesLabel?: string;
		// Text of a contract mode by mode name. Without one, the contract label stands.
		modes?: Record<string, string>;
		// Accessible name of the facts region.
		factsLabel: string;
		// Legend of the decision choice, drawn when the record offers more than one decision.
		decisionLabel: string;
		// Fact label by fact name.
		facts: Record<string, string>;
		// The fact that holds the record's status. The header shows it as a badge, so the fact list leaves it out.
		statusFact?: string;
		// Text of a value by fact name and value.
		choices: Record<string, Record<string, string>>;
		// Status tone by status fact and value. Neutral when absent.
		tones?: Record<string, Record<string, StatusTone>>;
		// Labels of the fields of every decision, keyed by field name.
		fields: FormFieldsLabels;
		moneyParts?: { amount: string; currency: string };
		// Copy by decision command id.
		decisions: Record<string, WorkbenchDecisionLabels>;
		// Text of the decision button while the decision is sent.
		submitting: string;
		required?: (label: string) => string;
		invalid?: (label: string) => string;
		errorSummaryTitle?: string;
		leave: UnsavedChangesLabels;
		// Text of the retry button of the error state.
		retry?: string | undefined;
		// Copy of each state the page draws.
		states: Partial<Record<TemplateState, { title: string; description?: string; action?: string }>>;
	}

	// A refusal of a decision. The sentence sits beside the field the rule governs; without one, it stands in the summary alone.
	export interface WorkbenchRefusal {
		command: string;
		field?: string;
		text: string;
	}

	// What the route's workspace snippet reads: whether its controls are disabled, and the state the page draws.
	export interface WorkspaceContext {
		disabled: boolean;
		state: TemplateState;
	}
</script>

<script lang="ts">
	import { untrack, type Snippet } from 'svelte';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Field, FieldLabel, FieldLegend, FieldSet } from '#lib/components/ui/field/index.js';
	import { RadioGroup, RadioGroupItem } from '#lib/components/ui/radio-group/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import ConfirmDialog from './ConfirmDialog.svelte';
	import ErrorSummary, { type ErrorSummaryItem } from './ErrorSummary.svelte';
	import FactList from './FactList.svelte';
	import FormFields from './FormFields.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import Split from './Split.svelte';
	import Stack from './Stack.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import UnsavedChangesGuard from './UnsavedChangesGuard.svelte';
	import {
		draftChanged,
		summaryTargetOf,
		formErrorItemsOf,
		labelFor,
		lineValidationsOf,
		messagesByFieldOf,
		payloadOf,
		readForcedState,
		routeBoundNamesOf,
		validationErrorsOf,
		type TemplateState as State
	} from './template-helpers.js';

	let {
		contract,
		entryFormats,
		labels,
		record = null,
		values = $bindable({}),
		errors = {},
		refusal = undefined,
		decision = $bindable(undefined),
		state: stateProp = 'ready',
		commands = [],
		options = {},
		uploads = {},
		lineItems = {},
		dateTimes = {},
		modes = undefined,
		modeId = $bindable(''),
		backHref = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		onDecide,
		onRetry = undefined,
		documentBody = undefined,
		workspace = undefined,
		workspaceDirty = false,
		class: className = ''
	}: {
		contract: WorkbenchContract;
		entryFormats: WorkbenchEntryFormats;
		labels: WorkbenchPageLabels;
		record?: WorkbenchRecord | null | undefined;
		// The draft of each decision, by command id, then by field name.
		values?: Record<string, FormValues>;
		// Messages from the route for the selected decision, by field name.
		errors?: Record<string, string>;
		refusal?: WorkbenchRefusal | undefined;
		// The command of the decision the person chose. Defaults to the first decision.
		decision?: string | undefined;
		state?: State | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		// The options of each reference field, by field name.
		options?: Record<string, readonly ComboboxOption[]> | undefined;
		// The upload of each file field, and the line configuration of each list, by field name.
		uploads?: Record<string, FormFieldUpload> | undefined;
		lineItems?: Record<string, FormFieldLineItems> | undefined;
		dateTimes?: Record<string, DateTimeFieldConfig> | undefined;
		// The modes drawn as toggle buttons. Given, they stand; else the contract modes are drawn.
		modes?: readonly UnderlineTabItem[] | undefined;
		modeId?: string;
		backHref?: string | undefined;
		// The guard action of the signed-out, no-business and forbidden states, forwarded to the frame.
		// Without them the guard copy of the drawn state and the back link stand.
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		onDecide: (command: string, values: FormValues) => void | Promise<void>;
		// Runs when the reader presses the retry button of the error state. No button is drawn without it.
		onRetry?: (() => void) | undefined;
		// The record document, beside the facts on wide containers and below them on narrow ones.
		documentBody?: Snippet | undefined;
		// The route's own work in the content region, in place of the record view. The route draws its controls with the context.
		workspace?: Snippet<[WorkspaceContext]> | undefined;
		// True while the route holds work it has not saved. It counts as unsaved changes for the guard.
		workspaceDirty?: boolean | undefined;
		class?: string | undefined;
	} = $props();

	const decisions = $derived(contract.workbench.decisions);

	// The modes drawn as toggle buttons: the given modes stand, else the contract modes
	// are drawn with the route text for a mode name where the route gives one.
	const effectiveModes = $derived<readonly UnderlineTabItem[]>(
		modes !== undefined && modes.length > 0
			? modes
			: (contract.workbench.modes ?? []).map((mode) => ({
					id: mode.name,
					label: labels.modes?.[mode.name] ?? mode.label
				}))
	);

	/** Selects a mode. The pressed button is the drawn state; the route reads modeId. */
	function selectMode(id: string): void {
		modeId = id;
	}

	// Each decision keeps its own draft; a decision the route gave no draft starts empty.
	untrack(() => {
		for (const option of contract.workbench.decisions) {
			values[option.command] ??= {};
		}
	});
	const initial = untrack(() => $state.snapshot(values) as Record<string, FormValues>);
	// A route-bound field takes no part in the unsaved-changes comparison: the route fills it, not the reader.
	const dirty = $derived(
		workspaceDirty ||
			decisions.some((option) =>
				draftChanged(
					initial[option.command] ?? {},
					values[option.command] ?? {},
					routeBoundNamesOf(option.fields)
				)
			)
	);

	const chosen = $derived(decisions.find((option) => option.command === decision) ?? decisions[0]);
	const copy = $derived(chosen === undefined ? undefined : labels.decisions[chosen.command]);
	const fields = $derived(chosen?.fields ?? []);

	// The states this template draws. A forced state from the address is honored only when the contract allows it.
	const drawable = $derived<readonly State[]>(
		(['ready', 'loading', 'submitting', 'not-found', 'forbidden', 'refused', 'error'] as const).filter(
			(token) => token === 'ready' || contract.states.includes(token)
		)
	);
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<State>(forced ?? stateProp);
	// Guard states come from the session, never from the address, so they pass through to the frame unforced.
	const frameState = $derived<PageFrameState>(
		shown === 'error'
			? 'error'
			: shown === 'signedOut' || shown === 'noBusiness'
				? shown
				: shown === 'not-found' || shown === 'forbidden'
					? 'forbidden'
					: 'ready'
	);
	const guardCopy = $derived(
		shown === 'not-found'
			? labels.states['not-found']
			: shown === 'signedOut'
				? labels.states.signedOut
				: shown === 'noBusiness'
					? labels.states.noBusiness
					: labels.states.forbidden
	);
	const decisionDrawn = $derived(
		chosen !== undefined && (shown === 'ready' || shown === 'refused' || shown === 'submitting')
	);

	// Sending holds the decision region: a second send does nothing until the first returns.
	let busy = $state(false);
	const locked = $derived(busy || shown === 'submitting');
	let confirming = $state(false);

	// Problems found by the template on the last send, and the attempt that found them.
	let localErrors = $state<Record<string, string>>({});
	let attempt = $state(0);

	const requiredText = $derived(labels.required ?? ((label: string) => `Enter ${label.toLowerCase()}`));
	const invalidText = $derived(labels.invalid ?? ((label: string) => `${label} is not valid`));

	function labelOf(name: string): string {
		return labelFor(name, labels.fields[name]?.label);
	}

	// The refusal applies to the decision it names. Route messages and local problems apply to the selected decision.
	const refusalHere = $derived(
		refusal !== undefined && chosen !== undefined && refusal.command === chosen.command ? refusal : undefined
	);
	const items = $derived(formErrorItemsOf(fields, { ...errors, ...localErrors }, refusalHere));
	const summaryItems = $derived<ErrorSummaryItem[]>(
		items.map((item) => ({ target: summaryTargetOf(fields, item), text: item.text }))
	);
	const messageByField = $derived(messagesByFieldOf(items));

	/** Selects a decision. Its draft stays where it was; the problems of the last send are cleared. */
	function choose(command: string): void {
		decision = command;
		localErrors = {};
	}

	async function send(command: string, draft: FormValues): Promise<void> {
		busy = true;
		try {
			await onDecide(command, draft);
		} finally {
			busy = false;
		}
	}

	async function submit(event: SubmitEvent): Promise<void> {
		event.preventDefault();
		if (locked || chosen === undefined) return;
		const command = chosen.command;
		localErrors = validationErrorsOf(fields, values[command] ?? {}, labelOf, {
			required: requiredText,
			invalid: invalidText,
			lines: lineValidationsOf(lineItems)
		});
		attempt += 1;
		if (Object.keys(localErrors).length > 0) return;
		await send(command, payloadOf($state.snapshot(values[command] ?? {}) as FormValues));
	}

	// A decision with no fields sends at once, or after its confirmation when the copy asks for one.
	function sendWithoutFields(): void {
		if (locked || chosen === undefined) return;
		if (copy?.confirm !== undefined) {
			confirming = true;
			return;
		}
		void send(chosen.command, {});
	}

	function confirmDecision(): void {
		if (chosen !== undefined) void send(chosen.command, {});
	}

	// The unsaved-changes guard lives in UnsavedChangesGuard; this page asks it through guard(proceed).
	let unsaved = $state<{ guard: (proceed: () => void) => void } | undefined>(undefined);

	/**
	 * Runs proceed when no decision draft is changed. Otherwise asks the user to stay or leave, and runs proceed only on leave.
	 * @param proceed the navigation the route wants to make.
	 */
	export function guard(proceed: () => void): void {
		unsaved?.guard(proceed);
	}

	// A decisions-only workbench declares no facts; the fact list is then empty and the panes draw no facts.
	const factRows = $derived((contract.workbench.facts ?? []).filter((fact) => fact.name !== labels.statusFact));

	function rawText(value: TemplateValue | undefined): string {
		if (value === null || value === undefined) return '';
		if (typeof value === 'object') return `${value.currency} ${value.amount}`;
		return String(value);
	}

	function choiceText(name: string, value: string): string {
		return labels.choices[name]?.[value] ?? value;
	}

	function valueOf(name: string): TemplateValue | undefined {
		return record?.[name];
	}

	const statusText = $derived(labels.statusFact === undefined ? '' : rawText(valueOf(labels.statusFact)));

	const factItems = $derived(
		factRows.map((fact) => ({
			name: fact.name,
			kind: fact.kind,
			label: labels.facts[fact.name] ?? fact.name,
			value: valueOf(fact.name) ?? null
		}))
	);
</script>

{#snippet statusBadge()}
	{#if labels.statusFact !== undefined && statusText !== ''}
		<StatusBadge
			label={choiceText(labels.statusFact, statusText)}
			tone={labels.tones?.[labels.statusFact]?.[statusText] ?? 'neutral'}
		/>
	{/if}
{/snippet}

{#snippet commandZone()}
	{#each commands as command (command.id)}
		<Button
			variant={command.primary ? 'default' : 'outline'}
			href={command.href}
			onclick={command.onclick}
			disabled={command.disabled}
			data-command={command.id}>{command.label}</Button
		>
	{/each}
{/snippet}

{#snippet panes()}
	{#if shown === 'loading'}
		<div role="status" aria-busy="true" class="grid gap-3" data-region="panes">
			<Skeleton class="h-4 w-1/2" />
			<Skeleton class="h-4 w-2/3" />
			<Skeleton class="h-4 w-1/3" />
		</div>
	{:else if workspace !== undefined}
		<fieldset data-region="workspace" disabled={locked} class="min-w-0">
			{@render workspace({ disabled: locked, state: shown })}
		</fieldset>
	{:else if record !== null && record !== undefined && factRows.length > 0}
		<section aria-label={labels.factsLabel} data-region="panes" class="@container min-w-0">
			<div class={cn('grid min-w-0 items-start gap-6', documentBody !== undefined && '@md:grid-cols-2')}>
				<FactList facts={factItems} {entryFormats} choices={labels.choices} tones={labels.tones} class="min-w-0" />
				{#if documentBody !== undefined}
					<div data-region="document" class="min-w-0">
						{@render documentBody()}
					</div>
				{/if}
			</div>
		</section>
	{:else if documentBody !== undefined}
		<div data-region="panes" class="min-w-0">
			<div data-region="document" class="min-w-0">
				{@render documentBody()}
			</div>
		</div>
	{/if}
{/snippet}

{#snippet decisionRegion()}
	{#if chosen !== undefined && copy !== undefined}
		<section aria-label={labels.decisionLabel} data-region="decision" class="min-w-0">
			<Stack gap="group">
				{#if decisions.length > 1}
					<FieldSet>
						<FieldLegend variant="label">{labels.decisionLabel}</FieldLegend>
						<RadioGroup value={chosen.command} onValueChange={choose}>
							{#each decisions as option, index (option.command)}
								{@const itemId = index === 0 ? 'decision' : `decision-${index}`}
								<Field orientation="horizontal">
									<RadioGroupItem id={itemId} value={option.command} />
									<FieldLabel for={itemId} class="min-h-11 sm:min-h-6">{labels.decisions[option.command]?.label}</FieldLabel>
								</Field>
							{/each}
						</RadioGroup>
					</FieldSet>
				{/if}
				<p class="text-sm break-words">{copy.sentence}</p>
				{#if summaryItems.length > 0}
					<div data-region="error-summary">
						{#key attempt}
							<ErrorSummary title={labels.errorSummaryTitle} items={summaryItems} />
						{/key}
					</div>
				{/if}
				{#if fields.length > 0}
					<form class="flex min-w-0 flex-col gap-group" onsubmit={submit} novalidate>
						<FormFields
							{fields}
							bind:values={values[chosen.command]}
							errors={messageByField}
							labels={labels.fields}
							{options}
							{uploads}
							{lineItems}
							{dateTimes}
							entryFormats={{ money: entryFormats.money, moment: entryFormats.moment }}
							moneyParts={labels.moneyParts}
							disabled={locked}
						/>
						<div>
							<Button type="submit" disabled={locked} aria-busy={locked} data-command={chosen.command}>
								{locked ? labels.submitting : copy.label}
							</Button>
						</div>
					</form>
				{:else}
					<div>
						<Button onclick={sendWithoutFields} disabled={locked} aria-busy={locked} data-command={chosen.command}>
							{locked ? labels.submitting : copy.label}
						</Button>
					</div>
				{/if}
			</Stack>
		</section>
	{/if}
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		documentTitle={labels.documentTitle}
		description={labels.description}
		{backHref}
		backLabel={labels.back ?? 'Back'}
		state={frameState}
		actions={commands.length > 0 ? commandZone : undefined}
		badge={statusBadge}
		errorTitle={labels.states.error?.title}
		errorMessage={labels.states.error?.description ?? null}
		{onRetry}
		retryLabel={labels.retry}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		guardActionHref={guardActionHref ?? backHref}
		guardActionLabel={guardActionLabel ?? guardCopy?.action ?? labels.back ?? 'Back'}
	>
		<Stack gap="section">
			{#if effectiveModes.length > 0}
				<div data-region="modes" class="min-w-0">
					<div
						role="group"
						aria-label={labels.modesLabel}
						class="inline-flex min-h-8 max-w-full flex-wrap items-center gap-1 rounded-lg bg-muted p-[2px]"
					>
						{#each effectiveModes as mode (mode.id)}
							{@const active = modeId === mode.id}
							{@const countText = tabCountText(mode)}
							<Button
								variant="ghost"
								size="sm"
								disabled={mode.disabled === true}
								aria-pressed={active}
								onclick={() => selectMode(mode.id)}
								class={cn(
									'min-h-7',
									active
										? 'bg-background text-foreground shadow-sm hover:bg-background'
										: 'text-muted-foreground'
								)}
							>
								{mode.label}
								{#if countText !== undefined}
									<span class="text-xs tabular-nums text-muted-foreground">{countText}</span>
								{/if}
							</Button>
						{/each}
					</div>
				</div>
			{/if}
			<Split aside="end" asideWidth="md" gap="section">
				{#snippet mainContent()}
					{@render panes()}
				{/snippet}
				{#snippet asideContent()}
					{#if decisionDrawn}
						{@render decisionRegion()}
					{/if}
				{/snippet}
			</Split>
		</Stack>
	</PageFrame>

	{#if copy?.confirm !== undefined && chosen !== undefined}
		<ConfirmDialog
			bind:open={confirming}
			title={copy.confirm.title}
			description={copy.confirm.description}
			confirmLabel={copy.label}
			cancelLabel={copy.confirm.cancel}
			onConfirm={confirmDecision}
		/>
	{/if}

	<UnsavedChangesGuard bind:this={unsaved} {dirty} labels={labels.leave} />
</div>
