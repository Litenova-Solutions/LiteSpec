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

	const toneConfig: Record<
		StatusTone,
		{ variant: 'default' | 'secondary' | 'destructive' | 'outline'; className: string; icon: StatusIcon }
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
		class: className
	}: {
		label: string;
		tone?: StatusTone;
		class?: string;
	} = $props();

	const config = $derived(toneConfig[tone]);
	const Icon = $derived(config.icon);
</script>

<Badge variant={config.variant} class={cn(config.className, className)}>
	<Icon class="size-3" aria-hidden="true" />
	{label}
</Badge>
