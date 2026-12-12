<script lang="ts" module>
	import type { ActionBannerPill } from './workflow-helpers.js';
	import type { StatusTone } from './status-tone.js';

	export type { ActionBannerPill, StatusTone };

</script>

<script lang="ts">
	import CircleIcon from '@lucide/svelte/icons/circle';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import InfoIcon from '@lucide/svelte/icons/info';
	import * as Alert from '#lib/components/ui/alert/index.js';
	import { cn } from '#lib/utils.js';
	import { pillToChip } from './workflow-helpers.js';
	import type { Snippet } from 'svelte';
	import AttentionChips from './AttentionChips.svelte';

	type ToneIcon = typeof CircleIcon;

	const toneConfig: Record<StatusTone, { tileClass: string; icon: ToneIcon }> = {
		neutral: {
			tileClass: 'border-status-neutral-border bg-status-neutral-bg text-status-neutral-fg',
			icon: CircleIcon
		},
		positive: {
			tileClass: 'border-status-positive-border bg-status-positive-bg text-status-positive-fg',
			icon: CircleCheckIcon
		},
		caution: {
			tileClass: 'border-status-caution-border bg-status-caution-bg text-status-caution-fg',
			icon: TriangleAlertIcon
		},
		destructive: {
			tileClass:
				'border-status-destructive-border bg-status-destructive-bg text-status-destructive-fg',
			icon: CircleXIcon
		},
		info: {
			tileClass: 'border-status-info-border bg-status-info-bg text-status-info-fg',
			icon: InfoIcon
		}
	};

	let {
		variant = 'cta-bar',
		tone = 'caution',
		title,
		description = undefined,
		pills = undefined,
		actions = undefined,
		compact = false,
		class: className = ''
	}: {
		variant?: 'cta-bar' | 'inline-alert';
		tone?: StatusTone;
		title: string;
		description?: string;
		pills?: readonly ActionBannerPill[];
		actions?: Snippet;
		compact?: boolean;
		class?: string;
	} = $props();

	const config = $derived(toneConfig[tone]);
	const Icon = $derived(config.icon);
	const chips = $derived((pills ?? []).map((pill) => pillToChip(pill, tone)));
	const hasDescription = $derived(description !== undefined && description !== '');
	const isCtaBar = $derived(variant === 'cta-bar');
</script>

<div class={cn('@container w-full min-w-0', className)}>
	<Alert.Root
		role={isCtaBar ? 'group' : 'alert'}
		aria-label={isCtaBar ? title : undefined}
		class={cn(
			isCtaBar
				? 'border-border bg-card has-data-[slot=alert-action]:pe-2.5'
				: config.tileClass,
			compact ? 'px-3 py-2.5' : 'px-4 py-3.5'
		)}
	>
		<Icon
			class={isCtaBar
				? cn('rounded-lg border p-1.5', config.tileClass, compact ? 'size-7' : 'size-8')
				: 'size-4'}
			aria-hidden="true"
		/>
		<Alert.Title class="font-semibold break-words">{title}</Alert.Title>
		{#if hasDescription}
			<Alert.Description class="tabular-nums break-words">{description}</Alert.Description>
		{/if}
		{#if chips.length > 0}
			<div class="col-start-2 min-w-0 pt-1.5">
				<AttentionChips items={chips} ariaLabel="Banner actions" />
			</div>
		{/if}
		{#if actions !== undefined}
			<Alert.Action
				class={cn(
					'flex flex-wrap items-center gap-2 [&_a]:min-h-8 [&_button]:min-h-8',
					isCtaBar && 'static col-start-2 justify-self-start pt-2'
				)}
			>
				{@render actions()}
			</Alert.Action>
		{/if}
	</Alert.Root>
</div>
