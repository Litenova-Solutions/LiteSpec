<script lang="ts">
  import { QueryClientProvider } from "@tanstack/svelte-query";
  import { ModeWatcher } from "mode-watcher";
  import AppShell from "#lib/components/blocks/AppShell.svelte";
  import { Button } from "#lib/components/ui/button/index.js";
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
      <Button variant="ghost" href="/auth/development/ava">{shell.signIn}</Button>
    {/snippet}
    {@render children()}
  </AppShell>
</QueryClientProvider>
