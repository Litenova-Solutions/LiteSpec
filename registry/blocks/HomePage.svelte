<script lang="ts" module>
	import type { DataTableColumnKind } from './table-helpers.js';
	import type { MomentPattern, MoneyPattern, TemplateValue } from './value-format.js';
	import type { TemplateCommand, TemplateState } from './template-helpers.js';
	import type { AttentionChipAction, AttentionChipItem } from './AttentionChips.svelte';
	import type { QueueListSection } from './QueueList.svelte';

	// The part of a home screen contract the template reads: the states the screen declares.
	export interface HomeContract {
		states: readonly TemplateState[];
	}

	export interface HomeEntryFormats {
		money: MoneyPattern;
		moment: MomentPattern;
	}

	// One summary figure. The template formats the value by its kind and draws it in the summary strip.
	export interface HomeFigure {
		label: string;
		value: TemplateValue;
		kind: DataTableColumnKind;
		hint?: string | undefined;
	}

	export interface HomeStateCopy {
		title: string;
		description?: string | undefined;
		// The button that leaves a page the person may not see.
		action?: string | undefined;
	}

	export interface HomePageLabels {
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string | undefined;
		// The back link text, shown only when the route passes backHref.
		back?: string | undefined;
		// Accessible label of the group of attention chips.
		attention: string;
		// Heading of the queues that need the person first.
		queues: string;
		// The retry button of the error state.
		retry?: string | undefined;
		states: Partial<Record<TemplateState, HomeStateCopy>>;
	}

	// The states the home template draws. A state the screen does not declare is never forced.
	const drawableStates: readonly TemplateState[] = ['ready', 'loading', 'empty', 'error', 'forbidden'];
</script>

<script lang="ts">
	import AttentionChips from './AttentionChips.svelte';
	import Cluster from './Cluster.svelte';
	import EmptyState from './EmptyState.svelte';
	import MetricStrip, { type MetricStripItem } from './MetricStrip.svelte';
	import PageFrame, { type PageFrameState } from './PageFrame.svelte';
	import QueueList from './QueueList.svelte';
	import Split from './Split.svelte';
	import Stack from './Stack.svelte';
	import Grid from './Grid.svelte';
	import { homeHasAttention, attentionChipsWithoutLink } from './layout-flow-helpers.js';
	import { homeFigureText } from './home-page-helpers.js';
	import { readForcedState, type TemplateState as State } from './template-helpers.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		contract,
		entryFormats,
		labels,
		state: stateProp = 'ready',
		commands = [],
		backHref = undefined,
		tabs = undefined,
		attention = [],
		attentionAction = undefined,
		banner = undefined,
		controls = undefined,
		figures = [],
		figure = undefined,
		queues = [],
		primary = undefined,
		secondary = undefined,
		content = undefined,
		emptyActions = undefined,
		guardActionHref = undefined,
		guardActionLabel = undefined,
		guardTitle = undefined,
		guardDescription = undefined,
		errorTraceId = null,
		onRetry = undefined,
		class: className = '',
	}: {
		contract: HomeContract;
		entryFormats: HomeEntryFormats;
		labels: HomePageLabels;
		state?: State | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		backHref?: string | undefined;
		tabs?: Snippet | undefined;
		attention?: readonly AttentionChipItem[] | undefined;
		attentionAction?: AttentionChipAction | undefined;
		banner?: Snippet | undefined;
		controls?: Snippet | undefined;
		figures?: readonly HomeFigure[] | undefined;
		// Drawn beside the value of each figure, for example a Sparkline of its trend. Without it the strip draws no figure.
		figure?: Snippet<[HomeFigure]> | undefined;
		queues?: readonly QueueListSection[] | undefined;
		primary?: Snippet | undefined;
		secondary?: Snippet | undefined;
		content?: Snippet | undefined;
		emptyActions?: Snippet | undefined;
		guardActionHref?: string | undefined;
		guardActionLabel?: string | undefined;
		guardTitle?: string | undefined;
		guardDescription?: string | undefined;
		errorTraceId?: string | null | undefined;
		onRetry?: (() => void) | undefined;
		class?: string | undefined;
	} = $props();

	// A forced state from the address is honored only when the screen declares it and the template draws it.
	const drawable = $derived<readonly State[]>(
		drawableStates.filter((token) => token === 'ready' || contract.states.includes(token)),
	);
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<State>(forced ?? stateProp);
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

	const hasAttention = $derived(homeHasAttention(attention.length, attentionAction !== undefined));
	const hasQueues = $derived(queues.length > 0);
	const hasFigures = $derived(figures.length > 0);
	const figureItems = $derived(
		figures.map((figure) => ({
			id: figure.label,
			label: figure.label,
			value: homeFigureText(figure.kind, figure.value, entryFormats),
			subtext: figure.hint,
		})),
	);
	function figureOf(id: string): HomeFigure | undefined {
		return figures.find((candidate) => candidate.label === id);
	}
	const unlinkedChipIds = $derived(attentionChipsWithoutLink(attention));

	// A chip that shows a count must link to the list it counts. The check runs when the chips
	// change, the same way PageFrame checks its commands.
	$effect(() => {
		if (unlinkedChipIds.length > 0) {
			throw new Error(
				`HomePage chips show a count and must link to the list they count: ${unlinkedChipIds.join(', ')}.`,
			);
		}
	});

	const attentionShown = $derived(shown === 'loading' || hasAttention || hasQueues || banner !== undefined);
	const summaryShown = $derived(shown === 'loading' || hasFigures || controls !== undefined);
	const contentShown = $derived(
		shown === 'empty' || (shown !== 'loading' && (primary !== undefined || secondary !== undefined || content !== undefined)),
	);
	const copyFor = (token: State) => labels.states[token] ?? { title: labels.title };
</script>

{#snippet metricFigure(item: MetricStripItem)}
	{@const source = figureOf(item.id)}
	{#if source !== undefined && figure !== undefined}
		{@render figure(source)}
	{/if}
{/snippet}

<div data-state={shown} class={cn('@container w-full min-w-0', className)}>
	<PageFrame
		title={labels.title}
		documentTitle={labels.documentTitle}
		description={labels.description}
		backHref={backHref}
		backLabel={labels.back}
		state={frameState}
		tabs={tabs}
		errorTitle={labels.states.error?.title}
		errorMessage={labels.states.error?.description ?? null}
		{errorTraceId}
		onRetry={onRetry}
		retryLabel={labels.retry}
		guardTitle={guardTitle ?? guardCopy?.title}
		guardDescription={guardDescription ?? guardCopy?.description}
		guardActionHref={guardActionHref}
		guardActionLabel={guardActionLabel ?? guardCopy?.action}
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
		{/snippet}

		<Stack gap="section">
			{#if attentionShown}
				<div data-region="attention">
					<Stack gap="group">
						{#if shown === 'loading'}
							<div class="flex flex-wrap gap-2" role="status" aria-busy="true">
								<Skeleton class="h-7 w-40" />
								<Skeleton class="h-7 w-32" />
							</div>
						{:else}
							{#if hasAttention}
								<AttentionChips items={attention} action={attentionAction} ariaLabel={labels.attention} />
							{/if}
							{#if banner !== undefined}
								{@render banner()}
							{/if}
							{#if hasQueues}
								<QueueList title={labels.queues} sections={queues} />
							{/if}
						{/if}
					</Stack>
				</div>
			{/if}

			{#if summaryShown}
				<div data-region="summary">
					<Stack gap="group">
						{#if shown === 'loading'}
							<div role="status" aria-busy="true">
								<Grid min="xs" gap="group">
									<Skeleton class="h-16 w-full" />
									<Skeleton class="h-16 w-full" />
									<Skeleton class="h-16 w-full" />
								</Grid>
							</div>
						{:else}
							{#if controls !== undefined}
								<Cluster gap="tight">{@render controls()}</Cluster>
							{/if}
							{#if hasFigures}
								<MetricStrip items={figureItems} figure={figure === undefined ? undefined : metricFigure} />
							{/if}
						{/if}
					</Stack>
				</div>
			{/if}

			{#if contentShown}
				<div data-region="content">
					{#if shown === 'empty'}
						<EmptyState
							kind="first-use"
							title={copyFor('empty').title}
							description={copyFor('empty').description}
							actions={emptyActions}
						/>
					{:else}
						<Stack gap="section">
							{#if primary !== undefined && secondary !== undefined}
								<!-- Both cards share one row, so they stretch to the same height. -->
								<Split aside="end" asideWidth="lg">
									{#snippet mainContent()}
										<div class="h-full min-w-0 [&>*]:h-full">{@render primary()}</div>
									{/snippet}
									{#snippet asideContent()}
										<div class="h-full min-w-0 [&>*]:h-full">{@render secondary()}</div>
									{/snippet}
								</Split>
							{:else if primary !== undefined}
								{@render primary()}
							{:else if secondary !== undefined}
								{@render secondary()}
							{/if}
							{#if content !== undefined}
								{@render content()}
							{/if}
						</Stack>
					{/if}
				</div>
			{/if}
		</Stack>
	</PageFrame>
</div>
