<script lang="ts" module>
	export type StatusTone = 'neutral' | 'positive' | 'caution' | 'destructive' | 'info';
</script>

<script lang="ts">
	import { Badge, type BadgeVariant } from '#lib/components/ui/badge/index.js';
	import CircleIcon from '@lucide/svelte/icons/circle';
	import CircleCheckIcon from '@lucide/svelte/icons/circle-check';
	import TriangleAlertIcon from '@lucide/svelte/icons/triangle-alert';
	import CircleXIcon from '@lucide/svelte/icons/circle-x';
	import InfoIcon from '@lucide/svelte/icons/info';
	import { cn } from '#lib/utils.js';

	type StatusIcon = typeof CircleIcon;

	const toneConfig: Record<
		StatusTone,
		{ variant: BadgeVariant; className: string; icon: StatusIcon }
	> = {
		neutral: { variant: 'outline', className: 'text-muted-foreground', icon: CircleIcon },
		positive: { variant: 'secondary', className: '', icon: CircleCheckIcon },
		caution: {
			variant: 'outline',
			className: 'border-border bg-accent text-accent-foreground',
			icon: TriangleAlertIcon
		},
		destructive: { variant: 'destructive', className: '', icon: CircleXIcon },
		info: { variant: 'outline', className: 'text-foreground', icon: InfoIcon }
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
	variant={toneConfig[tone].variant}
	title={truncateLabel ? label : undefined}
	class={cn(
		'shrink max-w-full min-w-0',
		!truncateLabel && 'whitespace-normal',
		toneConfig[tone].className,
		className
	)}
>
	{@const Icon = toneConfig[tone].icon}
	{#if showIcon}
		<Icon class="size-3 shrink-0" aria-hidden="true" />
	{/if}
	{#if truncateLabel}
		<span class="min-w-0 truncate">{label}</span>
	{:else}
		{label}
	{/if}
</Badge>
