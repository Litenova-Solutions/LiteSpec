<script lang="ts">
  import { QueryClientProvider } from "@tanstack/svelte-query";
  import { page } from "$app/state";
  import ShellTopbar from "#lib/components/blocks/ShellTopbar.svelte";
  import { ModeWatcher } from "#lib/app/ui/theme.ts";
  import { navigation as generated } from "#lib/app/navigation.generated.ts";
  import { setSessionContext } from "#lib/app/session/session.ts";
  import { readerWords } from "#lib/app/i18n/reader-words.svelte.ts";
  import "../app.css";
  import type { LayoutProps } from "./$types";

  let { data, children }: LayoutProps = $props();

  setSessionContext({ workspaceId: null, managerId: null });

  const words = readerWords();
  const shell = $derived(words.current.shell);
  const routeKey = $derived(page.url.pathname);
  // The topbar shows the everyday navigation only. The finance group stays
  // hidden without a detail-level switch, and its saved addresses keep
  // working for finance staff.
  const items = $derived(
    generated.groups
      .filter((group) => group.detailLevel == null)
      .flatMap((group) => group.items)
      .flatMap((item) => {
        const href = item.href;
        if (href == null || href.includes("{")) return [];
        return [
          {
            href,
            label: item.label,
            active: routeKey === href || routeKey.startsWith(`${href}/`),
          },
        ];
      }),
  );
</script>

<ModeWatcher />

<QueryClientProvider client={data.queryClient}>
  <ShellTopbar
    brandName={shell.appName}
    brandHref="/expenses"
    {items}
    skipToContentLabel={shell.skipToContent}
    toggleThemeLabel={shell.toggleTheme}
  >
    {@render children()}
  </ShellTopbar>
</QueryClientProvider>
