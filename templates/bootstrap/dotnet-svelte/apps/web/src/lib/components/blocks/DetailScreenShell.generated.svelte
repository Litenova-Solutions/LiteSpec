<!-- Written by litespec sync from the records. Edit the records, then run litespec sync. -->
<!-- @implements litespec/packs/svelte/ui-package#generate-shells-for-page-placed-crud-screens-only -->
<script lang="ts" module>
	import type { TemplateState } from '#lib/components/blocks/template-helpers.js';

	export interface TrailCrumb {
		label: string;
		href?: string | undefined;
	}

	export interface ScreenShellContext {
		canRender?: boolean | undefined;
		pageState?: TemplateState | undefined;
		error?: unknown;
		onRetry?: (() => void) | undefined;
		permissions?: readonly string[] | undefined;
	}

	export interface ScreenShellController {
		form?: unknown;
		fieldErrors?: Record<string, string> | undefined;
		errors?: Record<string, string> | undefined;
		refusal?: { field?: string; text: string } | undefined;
		refusalCode?: string | null | undefined;
		refusalCopy?: string | null | undefined;
		problem?: unknown;
		isSubmitting?: boolean | undefined;
		submit?: (() => void | Promise<void>) | undefined;
	}
</script>

<script lang="ts">
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { Button } from '#lib/components/ui/button/index.js';
	import DetailPage, {
		type DetailContract,
		type DetailEntryFormats,
		type DetailPageLabels,
		type DetailRecord
	} from '#lib/components/blocks/DetailPage.svelte';
	import {
		readForcedState,
		templateStates,
		type FormRefusal,
		type TemplateCommand
	} from '#lib/components/blocks/template-helpers.js';
	import { cn } from '#lib/utils.js';
	import { onMount, type Snippet } from 'svelte';

	const defaultEntryFormats: DetailEntryFormats = {
		money: 'code-and-the-currency-s-own-decimals',
		moment: 'one-form-per-table-with-the-zone-stated-once'
	};

	let {
		contract,
		labels,
		screen = undefined,
		state: stateProp = undefined,
		error = undefined,
		onRetry = undefined,
		commands = [],
		backHref = undefined,
		trail = undefined,
		entryFormats = defaultEntryFormats,
		record = null,
		titleFact = undefined,
		statusFact = undefined,
		refusal = undefined,
		narrowView = $bindable('list'),
		detailHref = undefined,
		controllers = undefined,
		notice = undefined,
		headerActions = undefined,
		tabs = undefined,
		dialogs = undefined,
		status = undefined,
		summary = undefined,
		facts = undefined,
		main = undefined,
		aside = undefined,
		activity = undefined,
		master = undefined,
		class: className = ''
	}: {
		contract: DetailContract;
		labels: DetailPageLabels;
		screen?: ScreenShellContext | undefined;
		state?: TemplateState | undefined;
		error?: unknown;
		onRetry?: (() => void) | undefined;
		commands?: readonly TemplateCommand[] | undefined;
		backHref?: string | undefined;
		trail?: readonly TrailCrumb[] | undefined;
		entryFormats?: DetailEntryFormats | undefined;
		record?: DetailRecord | Record<string, unknown> | object | null | undefined;
		titleFact?: string | undefined;
		statusFact?: string | undefined;
		refusal?: FormRefusal | undefined;
		narrowView?: 'list' | 'detail' | undefined;
		detailHref?: string | undefined;
		controllers?: Record<string, ScreenShellController> | undefined;
		notice?: Snippet | undefined;
		headerActions?: Snippet | undefined;
		tabs?: Snippet | undefined;
		dialogs?: Snippet | undefined;
		status?: Snippet<[DetailRecord | null]> | undefined;
		summary?: Snippet<[DetailRecord | null]> | undefined;
		facts?: Snippet<[DetailRecord | null]> | undefined;
		main?: Snippet<[DetailRecord | null]> | undefined;
		aside?: Snippet<[DetailRecord | null]> | undefined;
		activity?: Snippet | undefined;
		master?: Snippet | undefined;
		class?: string | undefined;
	} = $props();

	const drawableStates = templateStates.filter((token) => token !== 'signedOut' && token !== 'noBusiness');
	let forced = $state<TemplateState | null>(null);
	onMount(() => {
		forced = readForcedState(drawableStates);
	});
	const effectiveState = $derived<TemplateState>(
		forced ?? (screen?.canRender === false ? 'forbidden' : stateProp ?? screen?.pageState ?? 'ready')
	);
	const effectiveError = $derived(error ?? screen?.error);
	const effectiveOnRetry = $derived(onRetry ?? screen?.onRetry);
	const problem = $derived(parseProblem(effectiveError));
	function parseProblem(value: unknown): { title: string; detail?: string | undefined; traceId?: string | undefined } | null {
		if (value === null || value === undefined) return null;
		if (typeof value === 'string') return { title: 'Something went wrong', detail: value };
		if (value instanceof Error) return { title: value.name || 'Something went wrong', detail: value.message };
		if (typeof value === 'object') {
			const record = value as Record<string, unknown>;
			const title = typeof record.title === 'string' && record.title.length > 0 ? record.title : typeof record.code === 'string' && record.code.length > 0 ? record.code : 'Something went wrong';
			const detail = typeof record.detail === 'string' ? record.detail : typeof record.message === 'string' ? record.message : undefined;
			const traceId = typeof record.traceId === 'string' ? record.traceId : undefined;
			return { title, detail, traceId };
		}
		return { title: 'Something went wrong' };
	}
	const detailRecord = $derived((record ?? null) as DetailRecord | null);
	const controllerRefusal = $derived.by((): FormRefusal | undefined => {
		if (controllers === undefined) return undefined;
		for (const ctrl of Object.values(controllers)) {
			if (ctrl.refusal !== undefined) return ctrl.refusal;
			if (ctrl.refusalCopy) return { text: ctrl.refusalCopy };
		}
		return undefined;
	});
	const resolvedRefusal = $derived(refusal ?? controllerRefusal);
	const resolvedLabels = $derived<DetailPageLabels>({
		...labels,
		titleFact: titleFact ?? labels.titleFact,
		statusFact: statusFact ?? labels.statusFact,
		states: {
			...labels.states,
			...(problem !== null
				? { error: { title: labels.states.error?.title ?? problem.title, description: problem.detail ?? labels.states.error?.description } }
				: {}),
			...(resolvedRefusal !== undefined
				? { refused: { title: labels.states.refused?.title ?? resolvedRefusal.text, description: resolvedRefusal.text } }
				: {})
		}
	});
</script>

{#snippet documentBodySlot()}
	{#if main !== undefined}
		{@render main(detailRecord)}
	{/if}
{/snippet}

<div
	data-shell="DetailScreenShell"
	data-state={effectiveState}
	class={cn('@container flex w-full min-w-0 flex-col gap-4', className)}
>
	{#if (trail !== undefined && trail.length > 0) || headerActions !== undefined}
		<div class="flex flex-wrap items-center justify-between gap-2">
			{#if trail !== undefined && trail.length > 0}
				<nav aria-label="Breadcrumb" data-region="trail" class="flex flex-wrap items-center gap-1.5 text-sm text-muted-foreground">
					{#each trail as crumb, index (crumb.label + ':' + index)}
						{#if index > 0}<span aria-hidden="true">/</span>{/if}
						{#if crumb.href !== undefined}
							<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
							<a href={crumb.href} class="hover:text-foreground hover:underline">{crumb.label}</a>
						{:else}
							<span class="font-medium text-foreground">{crumb.label}</span>
						{/if}
					{/each}
				</nav>
			{:else}
				<span></span>
			{/if}
			{#if headerActions !== undefined && effectiveState !== 'forbidden'}
				<div data-region="header-actions" class="flex flex-wrap items-center gap-2">{@render headerActions()}</div>
			{/if}
		</div>
	{/if}
	{#if notice !== undefined}
		<div data-region="notice">{@render notice()}</div>
	{/if}
	{#if tabs !== undefined}
		<div data-region="tabs">{@render tabs()}</div>
	{/if}
	{#if problem !== null && effectiveState !== 'error'}
		<Alert.Root variant="destructive" data-region="problem" data-slot="problem-alert">
			<Alert.Title>{problem.title}</Alert.Title>
			{#if problem.detail}
				<Alert.Description>
					{problem.detail}
					{#if problem.traceId}
						<span class="mt-1 block font-mono text-xs">Trace ID: {problem.traceId}</span>
					{/if}
				</Alert.Description>
			{/if}
			{#if effectiveOnRetry !== undefined}
				<div class="mt-2">
					<Button variant="outline" size="sm" onclick={effectiveOnRetry}>Try again</Button>
				</div>
			{/if}
		</Alert.Root>
	{/if}
	{#if effectiveState !== 'forbidden'}
		{#if status !== undefined}
			<div data-region="status">{@render status(detailRecord)}</div>
		{/if}
		{#if summary !== undefined}
			<div data-region="summary">{@render summary(detailRecord)}</div>
		{/if}
		{#if resolvedRefusal !== undefined && effectiveState !== 'refused'}
			<Alert.Root variant="destructive" data-region="refusal">
				<Alert.Description>{resolvedRefusal.text}</Alert.Description>
			</Alert.Root>
		{/if}
	{/if}
	<div class={cn('grid min-w-0 gap-6', aside !== undefined && '@2xl:grid-cols-[minmax(0,1fr)_20rem]')}>
		<div class="min-w-0">
			<DetailPage
				{contract}
				{entryFormats}
				labels={resolvedLabels}
				record={detailRecord}
				state={effectiveState}
				{commands}
				{backHref}
				onRetry={effectiveOnRetry}
				{detailHref}
				{master}
				bind:narrowView
				documentBody={main !== undefined ? documentBodySlot : undefined}
				{activity}
			/>
			{#if facts !== undefined && effectiveState !== 'forbidden'}
				<div data-region="facts-slot" class="min-w-0">{@render facts(detailRecord)}</div>
			{/if}
		</div>
		{#if aside !== undefined && effectiveState !== 'forbidden'}
			<aside data-region="aside" class="min-w-0">{@render aside(detailRecord)}</aside>
		{/if}
	</div>
	{#if dialogs !== undefined}
		<div data-region="dialogs">{@render dialogs()}</div>
	{/if}
</div>
