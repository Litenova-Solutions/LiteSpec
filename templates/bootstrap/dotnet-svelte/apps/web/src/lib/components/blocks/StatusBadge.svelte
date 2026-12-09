<script lang="ts" module>
	export type StatusTone = 'neutral' | 'positive' | 'caution' | 'destructive' | 'info';
</script>

<script lang="ts">
	import { Badge } from '#lib/components/ui/badge/index.js';
	import CircleIcon from '@lucide/svelte/icons/circle';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import InfoIcon from '@lucide/svelte/icons/info';
	import { cn } from '#lib/utils.js';

	type StatusIcon = typeof CircleIcon;

	const toneConfig: Record<StatusTone, { className: string; icon: StatusIcon }> = {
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
		label,
		tone = 'neutral',
		truncateLabel = true,
		showIcon = true,
		class: className
	}: {
		label: string;
		tone?: StatusTone;
		truncateLabel?: boolean;
		showIcon?: boolean;
		class?: string;
	} = $props();
</script>

<Badge
	variant="outline"
	title={truncateLabel ? label : undefined}
	class={cn(
		'shrink max-w-full min-w-0',
		!truncateLabel && 'h-auto min-h-5 overflow-visible whitespace-normal',
		toneConfig[tone].className,
		className
	)}
>
	{@const Icon = toneConfig[tone].icon}
	{#if showIcon}
		<Icon class="size-3.5 shrink-0" aria-hidden="true" />
	{/if}
	{#if truncateLabel}
		<span class="min-w-0 truncate">{label}</span>
	{:else}
		{label}
	{/if}
</Badge>
