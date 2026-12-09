<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    align = "end",
    class: className = "",
    children,
    ...rest
  }: {
    align?: "start" | "center" | "end";
    class?: string;
    children?: Snippet;
  } = $props();

  function closeOnSelect(event: MouseEvent): void {
    const details = (event.currentTarget as HTMLElement).closest("details");
    if (details != null) details.removeAttribute("open");
  }
</script>

<div
  data-slot="dropdown-menu-content"
  class={cn(
    "absolute z-50 mt-1 min-w-32 rounded-md border bg-popover p-1 text-popover-foreground shadow-md",
    align === "start" ? "left-0" : "right-0",
    className,
  )}
  onclick={closeOnSelect}
  {...rest}
>
  {@render children?.()}
</div>
