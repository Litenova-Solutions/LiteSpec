<script lang="ts">
  import { cn } from "#lib/utils.js";
  import PanelLeftIcon from "@lucide/svelte/icons/panel-left";
  import { getSidebar } from "./context.js";

  let {
    label = "Toggle sidebar",
    class: className = "",
    ...rest
  }: {
    label?: string;
    class?: string;
  } = $props();

  const sidebar = getSidebar();
</script>

<button
  data-slot="sidebar-trigger"
  type="button"
  aria-label={label}
  aria-expanded={sidebar.collapsed ? "false" : "true"}
  class={cn(
    "inline-flex size-8 items-center justify-center rounded-md text-sm font-medium transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
    className,
  )}
  onclick={() => sidebar.toggle()}
  {...rest}
>
  <PanelLeftIcon class="size-4" aria-hidden="true" />
</button>
