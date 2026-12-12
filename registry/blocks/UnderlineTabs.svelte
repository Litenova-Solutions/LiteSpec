<script lang="ts" module>
	import type { UnderlineTabItem } from './workflow-helpers.js';

	export type { UnderlineTabItem };

	export type UnderlineTabsMode = 'tabs' | 'navigation';
</script>

<script lang="ts">
	import * as Tabs from '#lib/components/ui/tabs/index.js';
	import { cn } from '#lib/utils.js';
	import { tabCountText } from './workflow-helpers.js';

	let {
		items,
		value = $bindable(''),
		mode = 'tabs',
		ariaLabel = 'Sections',
		onValueChange = undefined,
		class: className = undefined
	}: {
		items: readonly UnderlineTabItem[];
		value?: string;
		mode?: UnderlineTabsMode;
		ariaLabel?: string;
		onValueChange?: (id: string) => void;
		class?: string;
	} = $props();

	const tabClass = 'min-h-11 @md:min-h-9';

	// Navigation mode draws the stock line trigger on links, so the same
	// underline and focus ring apply to a link and to a tab.
	const linkClass =
		'relative inline-flex h-9 items-center gap-1.5 rounded-md px-1.5 py-0.5 text-sm font-medium whitespace-nowrap text-muted-foreground transition-colors motion-reduce:transition-none hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-1 focus-visible:outline-ring after:absolute after:inset-x-0 after:-bottom-[5px] after:h-0.5 after:bg-foreground after:opacity-0 data-active:text-foreground data-active:after:opacity-100';

	function selectLink(event: MouseEvent, item: UnderlineTabItem): void {
		if (item.disabled === true) {
			event.preventDefault();
			return;
		}
		value = item.id;
		onValueChange?.(item.id);
	}
</script>

{#snippet tabContent(item: UnderlineTabItem)}
	<span class="max-w-56 truncate" title={item.label}>{item.label}</span>
	{#if tabCountText(item) !== undefined}
		<span class="text-xs tabular-nums text-muted-foreground">{tabCountText(item)}</span>
	{/if}
{/snippet}

{#if items.length > 0}
	<div class={cn('@container w-full min-w-0', className)}>
		<!-- Keyboard-scrollable region required by WCAG scrollable-region-focusable -->
		<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
		<div
			role="region"
			tabindex="0"
			aria-label={ariaLabel}
			class="overflow-x-auto overflow-y-hidden border-b border-border focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
		>
			{#if mode === 'navigation'}
				<nav aria-label={ariaLabel}>
					<div class="inline-flex min-w-max items-center gap-x-5 @md:gap-x-6">
						{#each items as item (item.id)}
							{@const active = value === item.id}
							{#if item.href !== undefined}
								<a
									href={item.href}
									data-active={active ? '' : undefined}
									aria-current={active ? 'page' : undefined}
									aria-disabled={item.disabled === true ? true : undefined}
									tabindex={item.disabled === true ? -1 : undefined}
									onclick={(event: MouseEvent) => selectLink(event, item)}
									class={cn(
										linkClass,
										tabClass,
										item.disabled === true && 'pointer-events-none opacity-50'
									)}
								>
									{@render tabContent(item)}
								</a>
							{:else}
								<span
									data-active={active ? '' : undefined}
									aria-current={active ? 'page' : undefined}
									class={cn(linkClass, tabClass, item.disabled === true && 'opacity-50')}
								>
									{@render tabContent(item)}
								</span>
							{/if}
						{/each}
					</div>
				</nav>
			{:else}
				<Tabs.Root bind:value {onValueChange}>
					<Tabs.List variant="line" aria-label={ariaLabel} class="min-w-max gap-x-5 @md:gap-x-6">
						{#each items as item (item.id)}
							<Tabs.Trigger
								value={item.id}
								disabled={item.disabled === true}
								class={cn(tabClass, 'flex-none')}
							>
								{@render tabContent(item)}
							</Tabs.Trigger>
						{/each}
					</Tabs.List>
				</Tabs.Root>
			{/if}
		</div>
	</div>
{/if}
