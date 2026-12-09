<script lang="ts" module>
	import type { StatusTone as BadgeStatusTone } from './StatusBadge.svelte';

	export type StatusTone = BadgeStatusTone;

	export interface ActionBannerPill {
		id: string;
		label: string;
		count?: number;
		tone?: StatusTone;
		href?: string;
		onSelect?: () => void;
	}
</script>

<script lang="ts">
	import CircleIcon from '@lucide/svelte/icons/circle';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import InfoIcon from '@lucide/svelte/icons/info';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	type ToneIcon = typeof CircleIcon;

	const toneConfig: Record<
		StatusTone,
		{ tileClass: string; iconClass: string; icon: ToneIcon }
	> = {
		neutral: {
			tileClass: 'border-status-neutral-border bg-status-neutral-bg text-status-neutral-fg',
			iconClass: 'text-status-neutral-fg',
			icon: CircleIcon
		},
		positive: {
			tileClass: 'border-status-positive-border bg-status-positive-bg text-status-positive-fg',
			iconClass: 'text-status-positive-fg',
			icon: CircleCheckIcon
		},
		caution: {
			tileClass: 'border-status-caution-border bg-status-caution-bg text-status-caution-fg',
			iconClass: 'text-status-caution-fg',
			icon: TriangleAlertIcon
		},
		destructive: {
			tileClass:
				'border-status-destructive-border bg-status-destructive-bg text-status-destructive-fg',
			iconClass: 'text-status-destructive-fg',
			icon: CircleXIcon
		},
		info: {
			tileClass: 'border-status-info-border bg-status-info-bg text-status-info-fg',
			iconClass: 'text-status-info-fg',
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
	const hasPills = $derived(pills !== undefined && pills.length > 0);
	const hasDescription = $derived(description !== undefined && description !== '');
</script>

{#snippet pillItem(pill: ActionBannerPill)}
	{@const pillTone = pill.tone ?? tone}
	{@const pillConfig = toneConfig[pillTone]}
	{@const PillIcon = pillConfig.icon}
	{#if pill.href !== undefined}
		<a
			href={pill.href}
			class={cn(
				'inline-flex min-h-8 items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-medium transition-colors motion-reduce:transition-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
				compact && 'min-h-6 px-2 py-0.5',
				pillConfig.tileClass
			)}
		>
			<PillIcon class="size-3.5 shrink-0" aria-hidden="true" />
			<span class="break-words">{pill.label}</span>
			{#if pill.count !== undefined}
				<span class="font-semibold tabular-nums">{pill.count}</span>
			{/if}
		</a>
	{:else if pill.onSelect !== undefined}
		<button
			type="button"
			onclick={() => pill.onSelect?.()}
			class={cn(
				'inline-flex min-h-8 items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-medium transition-colors motion-reduce:transition-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none',
				compact && 'min-h-6 px-2 py-0.5',
				pillConfig.tileClass
			)}
		>
			<PillIcon class="size-3.5 shrink-0" aria-hidden="true" />
			<span class="break-words">{pill.label}</span>
			{#if pill.count !== undefined}
				<span class="font-semibold tabular-nums">{pill.count}</span>
			{/if}
		</button>
	{:else}
		<span
			class={cn(
				'inline-flex min-h-8 items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-medium',
				compact && 'min-h-6 px-2 py-0.5',
				pillConfig.tileClass
			)}
		>
			<PillIcon class="size-3.5 shrink-0" aria-hidden="true" />
			<span class="break-words">{pill.label}</span>
			{#if pill.count !== undefined}
				<span class="font-semibold tabular-nums">{pill.count}</span>
			{/if}
		</span>
	{/if}
{/snippet}

<div class={cn('@container', className)}>
	<div
		class={cn(
			'rounded-xl border border-border bg-card',
			compact ? 'px-3 py-2.5 @md:px-4' : 'px-4 py-3.5 @md:px-5'
		)}
	>
		{#if variant === 'cta-bar'}
			<div
				class={cn(
					'flex flex-col @lg:flex-row @lg:items-center @lg:justify-between',
					compact ? 'gap-2' : 'gap-3'
				)}
			>
				<div class="flex min-w-0 items-start gap-3">
					<span
						class={cn(
							'mt-0.5 flex shrink-0 items-center justify-center rounded-lg border',
							compact ? 'size-7' : 'size-8',
							config.tileClass
						)}
					>
						<Icon class={compact ? 'size-3.5' : 'size-4'} aria-hidden="true" />
					</span>
					<div class="min-w-0 flex-1">
						<p class="text-sm font-semibold break-words">{title}</p>
						{#if hasDescription}
							<p class="mt-0.5 text-xs text-muted-foreground tabular-nums break-words">
								{description}
							</p>
						{/if}
						{#if hasPills}
							<div class={cn('flex flex-wrap items-center gap-1.5', compact ? 'mt-1.5' : 'mt-2')}>
								{#each pills ?? [] as pill (pill.id)}
									{@render pillItem(pill)}
								{/each}
							</div>
						{/if}
					</div>
				</div>
				{#if actions !== undefined}
					<div
						class={cn(
							'flex flex-wrap items-center @lg:shrink-0 @lg:pl-4 [&_a]:min-h-8 [&_button]:min-h-8',
							compact ? 'gap-1.5' : 'gap-2'
						)}
					>
						{@render actions()}
					</div>
				{/if}
			</div>
		{:else}
			<div
				class={cn(
					'flex flex-wrap items-center',
					compact ? 'gap-x-2 gap-y-1.5' : 'gap-x-3 gap-y-2'
				)}
			>
				<div class="flex min-w-0 flex-wrap items-center gap-1.5">
					<Icon class={cn('size-4 shrink-0', config.iconClass)} aria-hidden="true" />
					<p class="min-w-0 max-w-full text-xs font-medium break-words">{title}</p>
					{#if hasDescription}
						<p
							class="min-w-0 max-w-full text-xs text-muted-foreground tabular-nums break-words"
						>
							{description}
						</p>
					{/if}
					{#if hasPills}
						{#each pills ?? [] as pill (pill.id)}
							{@render pillItem(pill)}
						{/each}
					{/if}
				</div>
				{#if actions !== undefined}
					<div
						class={cn(
							'flex flex-wrap items-center @md:ml-auto [&_a]:min-h-8 [&_button]:min-h-8',
							compact ? 'gap-1.5' : 'gap-2'
						)}
					>
						{@render actions()}
					</div>
				{/if}
			</div>
		{/if}
	</div>
</div>
