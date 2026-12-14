<script lang="ts" module>
	export interface ActiveFilterChip {
		id: string;
		label: string;
		value: string;
		onRemove: () => void;
	}
</script>

<script lang="ts">
	import X from '@lucide/svelte/icons/x';
	import { cn } from '#lib/utils.js';
	import * as Button from '#lib/components/ui/button/index.js';

	// Each chip shows one applied filter and removes it when its button is pressed.
	// The optional reset all button clears every chip at once.
	let {
		chips,
		onResetAll = undefined,
		resetAllLabel = 'Reset all',
		removeLabel = 'Remove filter',
		maxVisibleNarrow = 3,
		moreLabel = undefined,
		showLessLabel = 'Show less',
		class: className = '',
	}: {
		chips: readonly ActiveFilterChip[];
		onResetAll?: (() => void) | undefined;
		resetAllLabel?: string | undefined;
		removeLabel?: string | undefined;
		maxVisibleNarrow?: number | undefined;
		moreLabel?: ((hidden: number) => string) | string | undefined;
		showLessLabel?: string | undefined;
		class?: string | undefined;
	} = $props();

	let expanded = $state(false);

	// At narrow container widths only the first chips show; the rest wait
	// behind a toggle. At wider widths every chip shows, toggle or not. Three
	// chips show by default; pass a larger limit to show more at narrow widths.
	const narrowLimit = $derived.by(() => {
		if (maxVisibleNarrow === undefined) return undefined;
		if (!Number.isFinite(maxVisibleNarrow) || maxVisibleNarrow <= 0) return undefined;
		return Math.floor(maxVisibleNarrow);
	});
	const hiddenCount = $derived(
		narrowLimit === undefined ? 0 : Math.max(0, chips.length - narrowLimit),
	);
	const canCollapse = $derived(narrowLimit !== undefined && hiddenCount > 0);
	const moreText = $derived.by(() => {
		if (typeof moreLabel === 'function') return moreLabel(hiddenCount);
		if (typeof moreLabel === 'string') {
			return moreLabel.replaceAll('{hidden}', String(hiddenCount)).replaceAll('{count}', String(hiddenCount));
		}
		return `+${hiddenCount} more`;
	});
</script>

{#if chips.length > 0}
	<div class={cn('@container flex flex-wrap items-center gap-2', className)}>
		{#each chips as chip, chipIndex (chip.id)}
			{@const collapsedHere =
				canCollapse && !expanded && narrowLimit !== undefined && chipIndex >= narrowLimit}
			<span
				class={cn(
					'inline-flex max-w-full items-center gap-1.5 rounded-full bg-secondary py-0 pe-1.5 ps-2.5 text-xs font-medium text-secondary-foreground',
					collapsedHere && 'hidden @md:inline-flex',
				)}
			>
				<span class="min-w-0 truncate py-1.5" title={`${chip.label}: ${chip.value}`}>
					<span class="font-semibold">{chip.label}:</span>
					<span>{chip.value}</span>
				</span>
				<button
					type="button"
					class="inline-flex min-h-11 min-w-11 -me-1.5 shrink-0 items-center justify-center rounded-full hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none @md:me-0 @md:min-h-6 @md:min-w-6"
					aria-label={`${removeLabel} ${chip.label}: ${chip.value}`}
					onclick={() => chip.onRemove()}
				>
					<X class="size-3" aria-hidden="true" />
				</button>
			</span>
		{/each}
		{#if canCollapse}
			<Button.Root
				variant="ghost"
				size="sm"
				class="@md:hidden"
				aria-expanded={expanded}
				onclick={() => {
					expanded = !expanded;
				}}
			>
				<span>{expanded ? showLessLabel : moreText}</span>
			</Button.Root>
		{/if}
		{#if onResetAll !== undefined}
			<Button.Root variant="ghost" size="sm" onclick={() => onResetAll?.()}>
				<X class="size-4" aria-hidden="true" />
				<span>{resetAllLabel}</span>
			</Button.Root>
		{/if}
	</div>
{/if}
