<script lang="ts" module>
	export interface PublicShellNavItem {
		href: string;
		label: string;
		current?: boolean | undefined;
	}

	export interface PublicShellLabels {
		skip: string;
		nav: string;
		footer: string;
	}
</script>

<script lang="ts">
	import { cn } from '#lib/utils.js';
	import type { Snippet } from 'svelte';

	let {
		labels,
		nav = [],
		brand,
		actions,
		banner,
		locale,
		footer,
		children,
		embedded = false,
		maxWidth = 'frame',
		class: className = ''
	}: {
		labels: PublicShellLabels;
		// The links of the header navigation. The current one is marked aria-current="page".
		nav?: readonly PublicShellNavItem[] | undefined;
		// The brand at the start of the header.
		brand?: Snippet | undefined;
		// Controls at the end of the header, such as a search button or a sign-in link.
		actions?: Snippet | undefined;
		// A band above the header, such as a sandbox notice. Drawn only when given.
		banner?: Snippet | undefined;
		// A locale switch at the end of the header. Drawn only when given.
		locale?: Snippet | undefined;
		// Legal and help links the consumer supplies.
		footer?: Snippet | undefined;
		children: Snippet;
		// Embedded for an iframe: no skip link and no header, and no full-height frame, so the shell fills the host frame. A banner and footer the route supplies are still drawn.
		embedded?: boolean | undefined;
		// frame for a catalog or a landing page, form-body for a single narrow task.
		maxWidth?: 'frame' | 'form-body' | undefined;
		class?: string | undefined;
	} = $props();
</script>

<div class={cn('@container flex min-w-0 flex-col bg-background text-foreground', !embedded && 'min-h-screen', className)}>
	{#if !embedded}
		<a
			href="#public-main"
			class="print:hidden sr-only focus:not-sr-only focus:absolute focus:top-2 focus:start-2 focus:z-50 focus:rounded-md focus:border focus:border-border focus:bg-background focus:px-3 focus:py-1.5 focus:text-sm focus:text-foreground focus:shadow-sm"
		>
			{labels.skip}
		</a>
	{/if}
	{#if banner !== undefined}
		<div class="w-full border-b print:hidden">
			<div class={cn('mx-auto flex w-full min-w-0 flex-wrap items-center gap-x-4 gap-y-1 px-4 py-2 text-sm @md:px-6', maxWidth === 'form-body' ? 'max-w-form-body' : 'max-w-frame')}>
				{@render banner()}
			</div>
		</div>
	{/if}
	{#if !embedded}
	<header class="w-full border-b print:hidden">
		<!-- The navigation wraps into the second row below 40rem and never hides behind a menu button. -->
		<div class="mx-auto flex w-full max-w-frame min-w-0 flex-wrap items-center gap-x-4 gap-y-2 px-4 py-2 min-h-14 @md:px-6">
			{#if brand !== undefined}
				<div class="flex min-w-0 items-center font-semibold tracking-tight">{@render brand()}</div>
			{/if}
			{#if actions !== undefined}
				<div class="order-2 ms-auto flex shrink-0 items-center gap-2 sm:order-3">{@render actions()}</div>
			{/if}
			{#if locale !== undefined}
				<div class="order-3 flex shrink-0 items-center gap-2 sm:order-4">{@render locale()}</div>
			{/if}
			{#if nav.length > 0}
				<nav aria-label={labels.nav} class="order-3 flex min-w-0 basis-full flex-wrap items-center gap-1 sm:order-2 sm:basis-auto sm:flex-1">
					{#each nav as item (item.href)}
						<!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
						<a
							href={item.href}
							aria-current={item.current ? 'page' : undefined}
							class="inline-flex min-h-11 items-center rounded-md px-2.5 text-sm transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring data-[current=true]:bg-accent data-[current=true]:font-medium @md:min-h-8"
							data-current={item.current ? 'true' : undefined}
						>
							{item.label}
						</a>
					{/each}
				</nav>
			{/if}
		</div>
	</header>
	{/if}
	<main
		id="public-main"
		tabindex="-1"
		class={cn('mx-auto w-full min-w-0 flex-1 p-4 @md:p-6', maxWidth === 'form-body' ? 'max-w-form-body' : 'max-w-frame')}
	>
		{@render children()}
	</main>
	{#if footer !== undefined}
		<footer aria-label={labels.footer} class="w-full border-t print:hidden">
			<div class="mx-auto w-full max-w-frame min-w-0 px-4 py-4 text-sm text-muted-foreground @md:px-6">
				{@render footer()}
			</div>
		</footer>
	{/if}
</div>
