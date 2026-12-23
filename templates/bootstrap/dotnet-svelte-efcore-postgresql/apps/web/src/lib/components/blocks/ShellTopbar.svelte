<script lang="ts">
	import { Button } from '#lib/components/ui/button/index.js';
	import { mode, toggleMode } from 'mode-watcher';
	import SunIcon from '@lucide/svelte/icons/sun';
	import MoonIcon from '@lucide/svelte/icons/moon';
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	export interface TopbarNavItem {
		href: string;
		label: string;
		active?: boolean;
	}

	let {
		brandName = 'App',
		brandHref = '/',
		items = [],
		actions,
		children,
		skipToContentLabel = 'Skip to main content',
		showThemeToggle = true,
		toggleThemeLabel = 'Toggle theme',
		navLabel = 'Primary',
		class: className
	}: {
		brandName?: string;
		brandHref?: string;
		items?: readonly TopbarNavItem[];
		actions?: Snippet;
		children: Snippet;
		skipToContentLabel?: string;
		showThemeToggle?: boolean;
		toggleThemeLabel?: string;
		navLabel?: string;
		class?: string;
	} = $props();
</script>

<div class={cn('@container flex min-h-screen flex-col bg-background text-foreground', className)}>
	<a
		href="#main-content"
		class="print:hidden sr-only focus:not-sr-only focus:absolute focus:top-2 focus:start-2 focus:z-50 focus:rounded-md focus:border focus:border-border focus:bg-background focus:px-3 focus:py-1.5 focus:text-sm focus:text-foreground focus:shadow-sm"
	>
		{skipToContentLabel}
	</a>
	<header class="sticky top-0 z-10 w-full border-b bg-background print:hidden">
		<!-- At narrow width the navigation takes the second row and scrolls on its own; from the medium container up it shares the first row. -->
		<div class="flex w-full max-w-frame min-w-0 flex-wrap items-center gap-x-4 gap-y-2 px-4 py-2 min-h-14 @md:px-6">
			<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
			<a
				href={brandHref}
				title={brandName}
				class="order-1 flex min-h-11 min-w-0 items-center rounded-sm text-sm font-semibold tracking-tight focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring @md:min-h-6"
			>
				<span class="truncate">{brandName}</span>
			</a>
			<div class="order-2 ms-auto flex shrink-0 items-center gap-2 @md:order-3">
				{#if showThemeToggle}
					<Button variant="ghost" size="icon-sm" class="min-h-11 min-w-11 @md:min-h-8 @md:min-w-8" onclick={toggleMode} aria-label={toggleThemeLabel}>
						{#if mode.current === 'dark'}
							<SunIcon class="size-4" aria-hidden="true" />
						{:else}
							<MoonIcon class="size-4" aria-hidden="true" />
						{/if}
					</Button>
				{/if}
				{@render actions?.()}
			</div>
			{#if items.length > 0}
				<!-- svelte-ignore a11y_no_noninteractive_tabindex -- scrollable region is focusable so keyboard users can scroll it -->
				<nav
					role="region"
					tabindex="0"
					class="order-3 flex min-w-0 basis-full items-center gap-1 overflow-x-auto overflow-y-hidden @md:order-2 @md:basis-auto @md:flex-1"
					aria-label={navLabel}
				>
					{#each items as item (item.href)}
						<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
						<a
							href={item.href}
							title={item.label}
							aria-current={item.active ? 'page' : undefined}
							class="inline-flex min-h-11 shrink-0 items-center whitespace-nowrap rounded-md px-2.5 text-sm transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring data-[active=true]:bg-accent data-[active=true]:font-medium @md:min-h-8"
							data-active={item.active ? 'true' : undefined}
						>
							{item.label}
						</a>
					{/each}
				</nav>
			{/if}
		</div>
	</header>
	<main id="main-content" tabindex="-1" class="w-full max-w-frame min-w-0 flex-1 p-4 print:max-w-none @md:p-6">
		{@render children()}
	</main>
</div>
