<script lang="ts">
  import { cn } from "#lib/utils.js";

  let {
    orientation = "horizontal",
    class: className = "",
    ...rest
  }: {
    orientation?: "horizontal" | "vertical";
    class?: string;
  } = $props();
</script>

<div
  data-slot="separator"
  role="separator"
  aria-orientation={orientation}
  class={cn(
    "shrink-0 bg-border",
    orientation === "horizontal" ? "h-px w-full" : "h-full w-px",
    className,
  )}
  {...rest}
></div>
