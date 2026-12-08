<script lang="ts">
  import { setContext } from "svelte";
  import { cn } from "#lib/utils.js";
  import { SIDEBAR_KEY, type SidebarState } from "./context.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();

  const state = $state<SidebarState>({
    collapsed: false,
    toggle: () => {
      state.collapsed = !state.collapsed;
    },
  });
  setContext(SIDEBAR_KEY, state);
</script>

<div data-slot="sidebar-provider" class={cn("flex min-h-svh w-full", className)} {...rest}>
  {@render children?.()}
</div>
