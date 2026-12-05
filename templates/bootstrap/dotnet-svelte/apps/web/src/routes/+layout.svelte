<script lang="ts">
  import { QueryClientProvider } from "@tanstack/svelte-query";
  import { AppShell, TextLink } from "@litespec/ui-svelte";
  import { page } from "$app/state";
  import { navigation as generated } from "#lib/app/navigation.generated.ts";
  import { words } from "#lib/app/i18n/en.ts";
  import "../styles.css";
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

<QueryClientProvider client={data.queryClient}>
  <AppShell
    appName={shell.appName}
    homeHref="/"
    {navigation}
    {routeKey}
    skipLink={shell.skipLink}
    navigationLabel={shell.navigationLabel}
    menuLabel={shell.menuLabel}
  >
    {#snippet workspace()}
      <TextLink label={shell.signIn} href="/auth/development/ava" />
    {/snippet}
    {@render children()}
  </AppShell>
</QueryClientProvider>
