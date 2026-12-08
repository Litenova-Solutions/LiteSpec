<script lang="ts" module>
	import type { StatusTone } from './StatusBadge.svelte';

	export type { StatusTone };

	export interface AttentionChipItem {
		id: string;
		label: string;
		countText: string;
		href: string;
		tone?: StatusTone | undefined;
	}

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
	import type { ButtonVariant } from '#lib/components/ui/button/index.js';
	import { cn } from '#lib/utils.js';

	type ChipIcon = typeof CircleIcon;

	const toneConfig: Record<
		StatusTone,
		{ variant: ButtonVariant; className: string; icon: ChipIcon }
	> = {
		neutral: { variant: 'outline', className: '', icon: CircleIcon },
		positive: { variant: 'secondary', className: '', icon: CircleCheckIcon },
		caution: {
			variant: 'outline',
			className: 'border-border bg-accent text-accent-foreground hover:bg-accent/80',
			icon: TriangleAlertIcon
		},
		destructive: { variant: 'destructive', className: '', icon: CircleXIcon },
		info: { variant: 'outline', className: '', icon: InfoIcon }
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

{#if items.length > 0 || action !== undefined}
	<div
		class={cn('@container flex flex-wrap items-center gap-2 @md:gap-3', className)}
		role="group"
		aria-label={ariaLabel}
	>
		{#each items as item (item.id)}
			{@const config = toneConfig[item.tone ?? 'neutral']}
			{@const Icon = config.icon}
			<Button.Root href={item.href} variant={config.variant} size="sm" class={config.className}>
				<Icon class="size-3.5" aria-hidden="true" />
				<span>{item.label}</span>
				<span class="font-semibold tabular-nums">{item.countText}</span>
			</Button.Root>
		{/each}
		{#if action !== undefined && action.href !== undefined}
			<Button.Root
				variant="ghost"
				size="sm"
				href={action.href}
				onclick={() => action.onSelect?.()}
			>
				{action.label}
			</Button.Root>
		{:else if action !== undefined && action.onSelect !== undefined}
			<Button.Root variant="ghost" size="sm" onclick={() => action.onSelect?.()}>
				{action.label}
			</Button.Root>
		{/if}
	</div>
{/if}
