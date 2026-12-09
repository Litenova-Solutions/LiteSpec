<script lang="ts">
  import { Button } from '#lib/components/ui/button/index.js';
  import { mode, toggleMode } from 'mode-watcher';
  import SunIcon from '@lucide/svelte/icons/sun';
  import MoonIcon from '@lucide/svelte/icons/moon';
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
  } = $props();
</script>

<div class="@container flex min-h-screen flex-col bg-background text-foreground">
  <a
    href="#main-content"
    class="sr-only focus:not-sr-only focus:absolute focus:top-2 focus:left-2 focus:z-50 focus:rounded-md focus:border focus:border-border focus:bg-background focus:px-3 focus:py-1.5 focus:text-sm focus:text-foreground focus:shadow-sm"
  >
    {skipToContentLabel}
  </a>
  <header class="sticky top-0 z-10 border-b bg-background">
    <div
      class="mx-auto flex min-h-14 w-full max-w-6xl flex-wrap items-center gap-x-4 gap-y-2 px-4 py-2 @md:px-6"
    >
      <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
      <a href={brandHref} title={brandName} class="min-w-0 truncate rounded-sm text-sm font-semibold tracking-tight focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">{brandName}</a>
      {#if items.length > 0}
        <nav class="flex min-w-0 flex-1 flex-wrap items-center gap-1" aria-label={navLabel}>
          {#each items as item (item.href)}
            <!-- eslint-disable-next-line svelte/no-navigation-without-resolve -- consumer routes pass final internal hrefs -->
            <a
              href={item.href}
              title={item.label}
              aria-current={item.active ? 'page' : undefined}
              class="max-w-full truncate rounded-md px-2.5 py-1.5 text-sm transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring data-[active=true]:bg-accent data-[active=true]:font-medium"
              data-active={item.active ? 'true' : undefined}
            >
              {item.label}
            </a>
          {/each}
        </nav>
      {/if}
      <div class="ml-auto flex min-w-0 flex-wrap items-center gap-2">
        {#if showThemeToggle}
          <Button variant="ghost" size="icon-sm" onclick={toggleMode} aria-label={toggleThemeLabel}>
            {#if mode.current === 'dark'}
              <SunIcon class="size-4" aria-hidden="true" />
            {:else}
              <MoonIcon class="size-4" aria-hidden="true" />
            {/if}
          </Button>
        {/if}
        {@render actions?.()}
      </div>
    </div>
  </header>
  <main id="main-content" tabindex="-1" class="mx-auto w-full min-w-0 max-w-6xl flex-1 p-4 @md:p-6">
    {@render children()}
  </main>
</div>
