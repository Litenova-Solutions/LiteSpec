<script lang="ts">
  import { QueryClientProvider } from "@tanstack/svelte-query";
  import { setSessionContext } from "#lib/app/session/session.ts";
  import type { LayoutProps } from "./$types";

  let { data, children }: LayoutProps = $props();

  setSessionContext({ workspaceId: null });
</script>

<QueryClientProvider client={data.queryClient}>
  {@render children()}
</QueryClientProvider>
