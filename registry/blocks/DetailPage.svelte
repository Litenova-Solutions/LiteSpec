<script lang="ts" module>
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { StatusTone } from './status-tone.js';
	import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';
	import type { TemplateCommand, TemplateState } from './template-helpers.js';

	// One record: the value of each fact name the read query returns.
	export type DetailRecord = Record<string, TemplateValue>;

	// The part of a detail screen contract the template reads. The generated contract
	// carries more fields; a structural subset is enough.
	export interface DetailContract {
		detail: {
			facts: readonly { name: string; kind: DataTableColumnKind }[];
		};
	}

	export interface DetailEntryFormats {
		money: MoneyPattern;
		moment: MomentPattern;
	}

	export interface DetailStateCopy {
		title: string;
		description?: string;
	}

	export interface DetailPageLabels {
		// The page title: the header title when no record is drawn, and the header title of a master-detail page.
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string;
		// Text of the back link, and of the not-found action that returns to the list.
		back: string;
		// Text of the retry button of the error state.
		retry: string;
		// Accessible names of the facts, activity and list regions.
		factsLabel: string;
		activityLabel: string;
		listLabel: string;
		// Text of the link to the full page, of the back to list button, and of the detail pane with no selection.
		openFullPage: string;
		backToList: string;
		emptyDetail: string;
		// The fact that holds the record's title and the fact that holds its status. The header shows both, so the fact list leaves them out.
		titleFact: string;
		statusFact: string;
		// Fact label by fact name.
		facts: Record<string, string>;
		// Text of a value by fact name and value.
		choices: Record<string, Record<string, string>>;
		// Status tone by status fact and value. Neutral when absent.
		tones?: Record<string, Record<string, StatusTone>>;
		// Copy of each state the page draws.
		states: Partial<Record<TemplateState, DetailStateCopy>>;
	}
</script>

<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import FactList, { type FactListItem } from './FactList.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import Split from './Split.svelte';
	import Stack from './Stack.svelte';
	import StatusBadge from './StatusBadge.svelte';
	import { rawTextOf } from './fact-list-helpers.js';
	import { factsToShow, masterDetailPaneState } from './layout-list-detail-helpers.js';
	import { readForcedState, type TemplateState as State } from './template-helpers.js';
	import type { Snippet } from 'svelte';

	let {
		contract,
		entryFormats,
		labels,
		record = null,
		state: stateProp = 'ready',
		commands = [],
		backHref = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		onRetry = undefined,
		detailHref = undefined,
		master = undefined,
		narrowView = $bindable('list'),
		onBackToList = undefined,
		documentBody = undefined,
		activity = undefined,
		class: className = '',
	}: {
		contract: DetailContract;
		entryFormats: DetailEntryFormats;
		labels: DetailPageLabels;
		record?: DetailRecord | null | undefined;
		state?: State | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		backHref?: string | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		onRetry?: (() => void) | undefined;
		detailHref?: string | undefined;
		master?: Snippet | undefined;
		narrowView?: 'list' | 'detail' | undefined;
		onBackToList?: (() => void) | undefined;
		documentBody?: Snippet | undefined;
		activity?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	// The states this template draws. A forced state from the address is honored only when it is one of them.
	const drawable: readonly State[] = ['ready', 'loading', 'not-found', 'forbidden', 'error', 'refused'];
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<State>(forced ?? stateProp);
	const frameState = $derived<PageFrameState>(
		shown === 'error'
			? 'error'
			: shown === 'signedOut' || shown === 'noBusiness'
				? shown
				: shown === 'not-found' || shown === 'forbidden'
					? 'forbidden'
					: 'ready',
	);
	const guardCopy = $derived(
		shown === 'signedOut'
			? labels.states.signedOut
			: shown === 'noBusiness'
				? labels.states.noBusiness
				: shown === 'not-found'
					? labels.states['not-found']
					: labels.states.forbidden,
	);

	// A master-detail page has a list pane; its detail pane is empty until a record is selected.
	const paneState = $derived(masterDetailPaneState(master !== undefined, record !== null));
	const factRows = $derived(factsToShow(contract.detail.facts, [labels.titleFact, labels.statusFact]));
	const zone = $derived<readonly TemplateCommand[]>(record === null ? [] : commands);

	function choiceText(name: string, value: string): string {
		return labels.choices[name]?.[value] ?? value;
	}

	function valueOf(name: string): TemplateValue | undefined {
		return record?.[name];
	}

	// The record title is the header title; a master-detail page keeps its own title in the header.
	const titleText = $derived(rawTextOf(valueOf(labels.titleFact)) || labels.title);
	const headerTitle = $derived(master === undefined ? titleText : labels.title);

	const statusText = $derived(rawTextOf(valueOf(labels.statusFact)));
	const statusProps = $derived(
		statusText === ''
			? undefined
			: {
					label: choiceText(labels.statusFact, statusText),
					tone: labels.tones?.[labels.statusFact]?.[statusText] ?? 'neutral',
				},
	);

	// The facts the fact list draws: the record's value of each fact, or a dash when the record holds none.
	const factItems = $derived<FactListItem[]>(
		factRows.map((fact) => ({
			name: fact.name,
			kind: fact.kind,
			label: labels.facts[fact.name] ?? fact.name,
			value: valueOf(fact.name) ?? null,
		})),
	);

	function backToList(): void {
		narrowView = 'list';
		onBackToList?.();
	}
</script>

{#snippet statusBadge()}
	{#if statusProps !== undefined}
		<StatusBadge label={statusProps.label} tone={statusProps.tone} />
	{/if}
{/snippet}

{#snippet commandZone()}
	{#each zone as command (command.id)}
		<Button
			variant={command.primary ? 'default' : 'outline'}
			href={command.href}
			onclick={command.onclick}
			disabled={command.disabled}
			data-command={command.id}>{command.label}</Button
		>
	{/each}
{/snippet}

{#snippet detailSide()}
	{#if shown === 'loading'}
		<div role="status" aria-busy="true" class="grid gap-3" data-region="facts">
			<Skeleton class="h-4 w-1/2" />
			<Skeleton class="h-4 w-2/3" />
			<Skeleton class="h-4 w-1/3" />
		</div>
	{:else if paneState === 'empty'}
		<p class="text-sm break-words text-muted-foreground">{labels.emptyDetail}</p>
	{:else if record !== null}
		<Stack gap="group">
			{#if master !== undefined}
				<div class="flex flex-wrap items-center gap-3">
					<div class="@lg:hidden">
						<Button variant="ghost" size="sm" onclick={backToList}>
							{labels.backToList}
						</Button>
					</div>
					{#if detailHref !== undefined}
						<Button variant="outline" size="sm" href={detailHref}>{labels.openFullPage}</Button>
					{/if}
				</div>
				<div class="flex flex-wrap items-center gap-2.5">
					<h2 class="min-w-0 text-section-title break-words">{titleText}</h2>
					{@render statusBadge()}
				</div>
			{/if}
			<div class={cn('grid min-w-0 items-start gap-6', documentBody !== undefined && '@lg:grid-cols-[minmax(0,1fr)_20rem]')}>
				<section
					aria-label={labels.factsLabel}
					data-region="facts"
					class={cn('min-w-0', documentBody !== undefined && '@lg:col-start-2 @lg:row-start-1')}
				>
					<FactList facts={factItems} {entryFormats} choices={labels.choices} tones={labels.tones} />
				</section>
				{#if documentBody !== undefined}
					<div data-region="document" class="min-w-0 @lg:col-start-1 @lg:row-start-1">
						{@render documentBody()}
					</div>
				{/if}
			</div>
			{#if activity !== undefined}
				<section aria-label={labels.activityLabel} data-region="activity" class="min-w-0">
					{@render activity()}
				</section>
			{/if}
		</Stack>
	{/if}
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={headerTitle}
		documentTitle={labels.documentTitle}
		description={labels.description}
		{backHref}
		backLabel={labels.back}
		state={frameState}
		actions={zone.length > 0 ? commandZone : undefined}
		badge={master === undefined ? statusBadge : undefined}
		errorTitle={labels.states.error?.title}
		errorMessage={labels.states.error?.description ?? null}
		{onRetry}
		retryLabel={labels.retry}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		guardActionHref={guardActionHref ?? backHref}
		guardActionLabel={guardActionLabel ?? labels.back}
	>
		<Stack gap="section">
			{#if shown === 'refused' && labels.states.refused !== undefined}
				<Alert.Root variant="destructive" data-region="refusal">
					<Alert.Title>{labels.states.refused.title}</Alert.Title>
					{#if labels.states.refused.description !== undefined}
						<Alert.Description>{labels.states.refused.description}</Alert.Description>
					{/if}
				</Alert.Root>
			{/if}
			{#if master !== undefined}
				<Split aside="start" asideWidth="md" gap="section">
					{#snippet mainContent()}
						<div class={cn('min-w-0', narrowView === 'list' && 'hidden @lg:block')}>
							{@render detailSide()}
						</div>
					{/snippet}
					{#snippet asideContent()}
						<section aria-label={labels.listLabel} class={cn('min-w-0', narrowView === 'detail' && 'hidden @lg:block')}>
							{@render master()}
						</section>
					{/snippet}
				</Split>
			{:else}
				{@render detailSide()}
			{/if}
		</Stack>
	</PageFrame>
</div>
