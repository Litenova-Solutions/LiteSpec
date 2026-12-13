<script lang="ts" module>
	import type { StatusTone } from './status-tone.js';
	import type { FactListEntryFormats, FactListItem } from './fact-list-helpers.js';

	export type { FactListEntryFormats, FactListItem };

	// Text of a status value by fact name and value. The value is shown as it is when the map names none.
	export type FactListChoices = Record<string, Record<string, string>>;

	// Tone of a status value by fact name and value. Neutral when the map names none.
	export type FactListTones = Record<string, Record<string, StatusTone>>;
</script>

<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';
	import StatusBadge from './StatusBadge.svelte';
	import { factTextOf, isNoFactValue, rawTextOf } from './fact-list-helpers.js';

	let {
		facts,
		entryFormats,
		choices = {},
		tones = {},
		class: className = '',
	}: {
		// One fact each, in the order they draw.
		facts: readonly FactListItem[];
		entryFormats: FactListEntryFormats;
		choices?: FactListChoices | undefined;
		tones?: FactListTones | undefined;
		class?: string | undefined;
	} = $props();

	function choiceText(name: string, value: string): string {
		return choices[name]?.[value] ?? value;
	}
</script>

{#snippet factValue(fact: FactListItem)}
	{#if isNoFactValue(fact.value)}
		-
	{:else if fact.kind === 'status'}
		<StatusBadge
			label={choiceText(fact.name, rawTextOf(fact.value))}
			tone={tones[fact.name]?.[rawTextOf(fact.value)] ?? 'neutral'}
		/>
	{:else}
		{factTextOf(fact.kind, fact.value, entryFormats)}
	{/if}
{/snippet}

{#snippet changeControl(fact: FactListItem)}
	{#if fact.changeHref !== undefined}
		<a href={fact.changeHref} class="ms-3 inline-flex min-h-11 items-center underline-offset-4 hover:underline @md:min-h-6">{fact.changeLabel}</a>
	{:else if fact.onChange !== undefined}
		<Button variant="link" size="sm" class="ms-3 min-h-11 @md:min-h-8" onclick={() => fact.onChange?.()}>
			{fact.changeLabel}
		</Button>
	{/if}
{/snippet}

<dl class={cn('grid gap-tight', className)}>
	{#each facts as fact (fact.name)}
		<div class="flex flex-wrap items-baseline justify-between gap-tight">
			<dt class="text-muted-foreground">{fact.label}</dt>
			<dd class={cn('min-w-0 text-end font-medium break-words', fact.kind === 'money' && 'tabular-nums')}>
				{@render factValue(fact)}
				{@render changeControl(fact)}
			</dd>
		</div>
	{/each}
</dl>
