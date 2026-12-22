<script lang="ts" module>
	import type { TemplateState } from './template-helpers.js';

	export type OutcomeTone = 'success' | 'info' | 'warning' | 'danger';

	// One reference fact of the result, such as the identifier of the record. The route formats the value.
	export interface OutcomeFact {
		label: string;
		value: string;
	}

	export interface OutcomeStateCopy {
		title: string;
		description?: string | undefined;
	}

	export interface OutcomePageLabels {
		// The one h1 of a ready result: what happened.
		title: string;
		// The browser tab and document title. Without it the document title is the page title.
		documentTitle?: string;
		description?: string | undefined;
		// The text of each tone mark, drawn beside its icon.
		tones: Record<OutcomeTone, string>;
		// The accessible name of the reference facts.
		facts: string;
		// The h1 and description of a state that is not ready.
		states: Partial<Record<Exclude<TemplateState, 'ready'>, OutcomeStateCopy>>;
	}
</script>

<script lang="ts">
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import InfoIcon from '@lucide/svelte/icons/info';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import { Button } from '#lib/components/ui/button/index.js';
	import { Skeleton } from '#lib/components/ui/skeleton/index.js';
	import { cn } from '#lib/utils.js';
	import Cluster from './Cluster.svelte';
	import Stack from './Stack.svelte';
	import { readForcedState, type TemplateCommand as Command, type TemplateState as State } from './template-helpers.js';

	let {
		tone,
		labels,
		facts = [],
		commands = [],
		state: stateProp = 'ready',
		class: className = ''
	}: {
		tone: OutcomeTone;
		labels: OutcomePageLabels;
		facts?: readonly OutcomeFact[] | undefined;
		commands?: readonly Command[] | undefined;
		state?: State | undefined;
		class?: string | undefined;
	} = $props();

	// The states this template draws. A forced state from the address is honored only when the page draws it.
	const drawable: readonly State[] = ['ready', 'loading', 'not-found', 'error'];
	let forced = $state<State | null>(null);
	$effect(() => {
		forced = readForcedState(drawable);
	});
	const shown = $derived<State>(forced ?? stateProp);

	// A result that is not ready carries its own tone: a missing record is a warning, a failure is a danger.
	const markTone = $derived<OutcomeTone | undefined>(
		shown === 'ready' ? tone : shown === 'not-found' ? 'warning' : shown === 'error' ? 'danger' : undefined
	);
	const copy = $derived(shown === 'ready' ? { title: labels.title, description: labels.description } : labels.states[shown]);

	const toneClass: Record<OutcomeTone, string> = {
		success: 'border-status-positive-border bg-status-positive-bg text-status-positive-fg',
		info: 'border-status-info-border bg-status-info-bg text-status-info-fg',
		warning: 'border-status-caution-border bg-status-caution-bg text-status-caution-fg',
		danger: 'border-status-destructive-border bg-status-destructive-bg text-status-destructive-fg'
	};

	const toneIcon = {
		success: CircleCheckIcon,
		info: InfoIcon,
		warning: TriangleAlertIcon,
		danger: CircleXIcon
	} as const;

	const primaryCount = $derived(commands.filter((command) => command.primary === true).length);
	// The next region offers one primary command and at most two secondary ones.
	$effect(() => {
		if (primaryCount > 1 || commands.length > 3) {
			throw new Error(
				`OutcomePage offers ${commands.length} next commands with ${primaryCount} primary; the limit is one primary and three in all.`
			);
		}
	});
</script>

<svelte:head>
	<title>{labels.documentTitle ?? copy?.title ?? labels.title}</title>
</svelte:head>

<div data-state={shown} class={cn('@container w-full min-w-0 max-w-form-body', className)}>
	<Stack gap="section">
		<div data-region="result" class="min-w-0">
			{#if shown === 'loading'}
				<Stack gap="group" class="min-w-0">
					<h1 class="break-words text-xl font-semibold tracking-tight [overflow-wrap:anywhere]">{labels.title}</h1>
					<div class="grid gap-3" role="status" aria-busy="true">
						<Skeleton class="h-7 w-40" />
						<Skeleton class="h-4 w-full" />
						<Skeleton class="h-4 w-2/3" />
					</div>
				</Stack>
			{:else}
				<Stack gap="group" class="min-w-0">
					{#if markTone !== undefined}
						{@const MarkIcon = toneIcon[markTone]}
						<div
							class={cn(
								'inline-flex w-fit max-w-full items-center gap-2 rounded-md border px-2.5 py-1 text-sm font-medium',
								toneClass[markTone]
							)}
						>
							<MarkIcon class="size-4 shrink-0" aria-hidden="true" />
							<span class="min-w-0 break-words">{labels.tones[markTone]}</span>
						</div>
					{/if}
					<h1 class="break-words text-xl font-semibold tracking-tight [overflow-wrap:anywhere]">{copy?.title}</h1>
					{#if copy?.description}
						<p class="text-muted-foreground max-w-prose text-sm break-words [overflow-wrap:anywhere]">
							{copy.description}
						</p>
					{/if}
					{#if shown === 'ready' && facts.length > 0}
						<dl aria-label={labels.facts} class="grid min-w-0 grid-cols-[auto_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
							{#each facts as fact (fact.label)}
								<dt class="text-muted-foreground">{fact.label}</dt>
								<dd class="min-w-0 break-words font-medium [overflow-wrap:anywhere]">{fact.value}</dd>
							{/each}
						</dl>
					{/if}
				</Stack>
			{/if}
		</div>

		{#if shown !== 'loading' && commands.length > 0}
			<div data-region="next">
				<Cluster gap="group">
					{#each commands as command (command.id)}
						<Button
							variant={command.primary ? 'default' : 'outline'}
							href={command.href}
							type={command.href === undefined ? 'button' : undefined}
							onclick={command.onclick}
							disabled={command.disabled}
							data-command={command.id}
							data-primary={command.primary ? '' : undefined}
							class="min-h-11 @md:min-h-8">{command.label}</Button
						>
					{/each}
				</Cluster>
			</div>
		{/if}
	</Stack>
</div>
