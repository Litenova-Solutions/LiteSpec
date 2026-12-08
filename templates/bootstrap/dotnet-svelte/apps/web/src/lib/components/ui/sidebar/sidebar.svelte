<script lang="ts">
  import { cn } from "#lib/utils.js";
  import { getSidebar } from "./context.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();

  const sidebar = getSidebar();
</script>

<aside
  data-slot="sidebar"
  class={cn(
    "w-64 shrink-0 flex-col gap-2 border-r bg-card p-2 text-card-foreground max-md:fixed max-md:inset-y-0 max-md:left-0 max-md:z-40",
    sidebar.collapsed ? "hidden" : "flex",
    className,
  )}
  {...rest}
>
  {@render children?.()}
</aside>
