<script lang="ts">
  import { QueryClientProvider } from "@tanstack/svelte-query";
  import { ModeWatcher } from "mode-watcher";
  import AppShell from "#lib/components/blocks/AppShell.svelte";
  import { page } from "$app/state";
  import { navigation as generated } from "#lib/app/navigation.generated.ts";
  import { words } from "#lib/app/i18n/en.ts";
  import "../app.css";
  import type { LayoutProps } from "./$types";

  let { data, children }: LayoutProps = $props();

  const shell = words.shell;
  const routeKey = $derived(page.url.pathname);
  const navigation = $derived({
    ...generated,
    groups: generated.groups.map((group) => ({
      ...group,
      items: group.items.map((item) => ({
        ...item,
        active:
          item.href === "/"
            ? routeKey === "/"
            : routeKey === item.href || routeKey.startsWith(`${item.href}/`),
      })),
    })),
  });
</script>

<ModeWatcher />

<QueryClientProvider client={data.queryClient}>
  <AppShell
    brandName={shell.appName}
    brandHref="/"
    {navigation}
    skipToContentLabel={shell.skipLink}
    toggleThemeLabel={shell.themeToggle}
  >
    {#snippet headerActions()}
      <a
        href="/auth/development/ava"
        class="inline-flex h-8 items-center rounded-md px-3 text-sm font-medium transition-colors hover:bg-accent hover:text-accent-foreground"
      >
        {shell.signIn}
      </a>
    {/snippet}
    {@render children()}
  </AppShell>
</QueryClientProvider>
