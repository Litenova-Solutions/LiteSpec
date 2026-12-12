<script lang="ts" module>
	import type { AttentionChipItem } from './workflow-helpers.js';
	import type { StatusTone } from './status-tone.js';

	export type { AttentionChipItem, StatusTone };

	export interface AttentionChipAction {
		label: string;
		href?: string | undefined;
		onSelect?: (() => void) | undefined;
	}
</script>

<script lang="ts">
	import CircleIcon from '@lucide/svelte/icons/circle';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import InfoIcon from '@lucide/svelte/icons/info';
	import * as Button from '#lib/components/ui/button/index.js';
	import { Badge } from '#lib/components/ui/badge/index.js';
	import { cn } from '#lib/utils.js';

	type ChipIcon = typeof CircleIcon;

	const toneConfig: Record<StatusTone, { className: string; icon: ChipIcon }> = {
		neutral: {
			className: 'border-status-neutral-border bg-status-neutral-bg text-status-neutral-fg',
			icon: CircleIcon
		},
		positive: {
			className: 'border-status-positive-border bg-status-positive-bg text-status-positive-fg',
			icon: CircleCheckIcon
		},
		caution: {
			className: 'border-status-caution-border bg-status-caution-bg text-status-caution-fg',
			icon: TriangleAlertIcon
		},
		destructive: {
			className:
				'border-status-destructive-border bg-status-destructive-bg text-status-destructive-fg',
			icon: CircleXIcon
		},
		info: {
			className: 'border-status-info-border bg-status-info-bg text-status-info-fg',
			icon: InfoIcon
		}
	};

	let {
		items,
		action = undefined,
		ariaLabel = 'Items needing attention',
		class: className = ''
	}: {
		items: readonly AttentionChipItem[];
		action?: AttentionChipAction | undefined;
		ariaLabel?: string | undefined;
		class?: string | undefined;
	} = $props();
</script>

{#snippet chipBody(item: AttentionChipItem, Icon: ChipIcon)}
	<Icon class="size-3.5 shrink-0" aria-hidden="true" />
	<span class="min-w-0 truncate" title={item.label}>{item.label}</span>
	{#if item.countText !== undefined}
		<Badge variant="outline" class="h-auto min-h-5 shrink-0 font-semibold tabular-nums">{item.countText}</Badge>
	{/if}
{/snippet}

{#if items.length > 0 || action !== undefined}
	<div class={cn('@container w-full min-w-0', className)} role="group" aria-label={ariaLabel}>
		<div class="flex flex-wrap items-center gap-2 @md:gap-3">
			{#each items as item (item.id)}
				{@const config = toneConfig[item.tone ?? 'neutral']}
				{#if item.href !== undefined}
					<Button.Root
						href={item.href}
						variant="outline"
						size="sm"
						class={cn(config.className, 'max-w-full min-w-0 shrink')}
					>
						{@render chipBody(item, config.icon)}
					</Button.Root>
				{:else if item.onSelect !== undefined}
					<Button.Root
						variant="outline"
						size="sm"
						onclick={() => item.onSelect?.()}
						class={cn(config.className, 'max-w-full min-w-0 shrink')}
					>
						{@render chipBody(item, config.icon)}
					</Button.Root>
				{:else}
					<Badge
						variant="outline"
						class={cn(
							config.className,
							'h-7 max-w-full min-w-0 shrink gap-1 px-2.5 text-[0.8rem] font-medium'
						)}
					>
						{@render chipBody(item, config.icon)}
					</Badge>
				{/if}
			{/each}
			{#if action !== undefined && action.href !== undefined}
				<Button.Root variant="ghost" size="sm" href={action.href}>
					{action.label}
				</Button.Root>
			{:else if action !== undefined && action.onSelect !== undefined}
				<Button.Root variant="ghost" size="sm" onclick={() => action.onSelect?.()}>
					{action.label}
				</Button.Root>
			{/if}
		</div>
	</div>
{/if}
