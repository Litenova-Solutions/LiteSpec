<script lang="ts" module>
	export interface UnderlineTabItem {
		id: string;
		label: string;
		count?: number;
		countText?: string;
		disabled?: boolean;
		href?: string;
	}
</script>

<script lang="ts">
	import { cn } from '#lib/utils.js';

	let {
		items,
		value = $bindable(''),
		ariaLabel = 'Sections',
		onValueChange = undefined,
		class: className = undefined
	}: {
		items: readonly UnderlineTabItem[];
		value?: string;
		ariaLabel?: string;
		onValueChange?: (id: string) => void;
		class?: string;
	} = $props();

	const tabBaseClass =
		'min-h-10 @md:min-h-9 pb-2.5 border-b-2 -mb-px text-sm transition-colors motion-reduce:transition-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-inset';

	let containerEl = $state<HTMLDivElement | null>(null);

	const hasLinks = $derived(items.some((item) => item.href !== undefined));

	// Roving tabindex target: the selected enabled tab, else the first enabled tab.
	const tabbableId = $derived.by((): string | undefined => {
		const enabled = items.filter((item) => !item.disabled);
		if (enabled.some((item) => item.id === value)) {
			return value;
		}
		return enabled[0]?.id;
	});

	function tabCountText(item: UnderlineTabItem): string | undefined {
		if (item.countText !== undefined) {
			return item.countText;
		}
		if (item.count !== undefined) {
			return String(item.count);
		}
		return undefined;
	}

	function selectItem(item: UnderlineTabItem): void {
		if (item.disabled === true) {
			return;
		}
		value = item.id;
		onValueChange?.(item.id);
	}

	function focusTab(id: string): void {
		containerEl
			?.querySelectorAll<HTMLButtonElement>('button[role="tab"]')
			.forEach((element) => {
				if (element.dataset.tabId === id) {
					element.focus();
				}
			});
	}

	function handleTabKeydown(event: KeyboardEvent, item: UnderlineTabItem): void {
		const enabled = items.filter((entry) => !entry.disabled && entry.href === undefined);
		if (enabled.length === 0) {
			return;
		}
		const currentIndex = enabled.findIndex((entry) => entry.id === item.id);
		let nextIndex: number | undefined;
		switch (event.key) {
			case 'ArrowRight':
				nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % enabled.length;
				break;
			case 'ArrowLeft':
				nextIndex =
					currentIndex < 0
						? enabled.length - 1
						: (currentIndex - 1 + enabled.length) % enabled.length;
				break;
			case 'Home':
				nextIndex = 0;
				break;
			case 'End':
				nextIndex = enabled.length - 1;
				break;
			default:
				return;
		}
		event.preventDefault();
		const nextItem = enabled[nextIndex];
		if (nextItem === undefined) {
			return;
		}
		selectItem(nextItem);
		focusTab(nextItem.id);
	}

	function handleLinkClick(event: MouseEvent, item: UnderlineTabItem): void {
		if (item.disabled === true) {
			event.preventDefault();
			return;
		}
		selectItem(item);
	}
</script>

{#snippet tabContent(item: UnderlineTabItem)}
	<span class="max-w-56 truncate" title={item.label}>{item.label}</span>
	{#if tabCountText(item) !== undefined}
		<span class="text-xs tabular-nums text-muted-foreground">{tabCountText(item)}</span>
	{/if}
{/snippet}

{#if items.length > 0}
	<div bind:this={containerEl} class={cn('@container w-full min-w-0', className)}>
		<!-- Keyboard-scrollable region required by WCAG scrollable-region-focusable -->
		<!-- svelte-ignore a11y_no_noninteractive_tabindex -->
		<div
			role="region"
			tabindex="0"
			aria-label={ariaLabel}
			class="overflow-x-auto overflow-y-hidden border-b border-border focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
		>
		{#if hasLinks}
			<nav
				aria-label={ariaLabel}
				class="flex min-w-max flex-nowrap items-center gap-x-5 @md:gap-x-6"
			>
				{#each items as item (item.id)}
					{@const active = value === item.id}
					{#if item.href !== undefined}
						<a
							href={item.href}
							aria-current={active ? 'page' : undefined}
							aria-disabled={item.disabled === true ? true : undefined}
							tabindex={item.disabled === true ? -1 : undefined}
							onclick={(event: MouseEvent) => handleLinkClick(event, item)}
							class={cn(
								tabBaseClass,
								'inline-flex items-center gap-1.5',
								active
									? 'border-foreground text-foreground font-medium'
									: 'border-transparent text-muted-foreground hover:text-foreground',
								item.disabled === true && 'pointer-events-none opacity-50'
							)}
						>
							{@render tabContent(item)}
						</a>
					{:else}
						<button
							type="button"
							disabled={item.disabled === true}
							aria-current={active ? 'page' : undefined}
							onclick={() => selectItem(item)}
							class={cn(
								tabBaseClass,
								'inline-flex items-center gap-1.5',
								active
									? 'border-foreground text-foreground font-medium'
									: 'border-transparent text-muted-foreground hover:text-foreground',
								item.disabled === true && 'opacity-50'
							)}
						>
							{@render tabContent(item)}
						</button>
					{/if}
				{/each}
			</nav>
		{:else}
			<div
				role="tablist"
				aria-label={ariaLabel}
				class="flex min-w-max flex-nowrap items-center gap-x-5 @md:gap-x-6"
			>
				{#each items as item (item.id)}
					{@const active = value === item.id}
					<button
						type="button"
						role="tab"
						data-tab-id={item.id}
						aria-selected={active}
						tabindex={item.id === tabbableId ? 0 : -1}
						disabled={item.disabled === true}
						onclick={() => selectItem(item)}
						onkeydown={(event: KeyboardEvent) => handleTabKeydown(event, item)}
						class={cn(
							tabBaseClass,
							'inline-flex items-center gap-1.5',
							active
								? 'border-foreground text-foreground font-medium'
								: 'border-transparent text-muted-foreground hover:text-foreground',
							item.disabled === true && 'opacity-50'
						)}
					>
						{@render tabContent(item)}
					</button>
				{/each}
			</div>
		{/if}
		</div>
	</div>
{/if}
