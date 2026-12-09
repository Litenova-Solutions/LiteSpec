<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    class: className = "",
    children,
    ...rest
  }: {
    variant?: "default" | "icon";
    class?: string;
    children?: Snippet;
  } = $props();
</script>

<div
  data-slot="empty-media"
  class={cn(
    "flex items-center justify-center",
    variant === "icon" && "rounded-lg border bg-muted p-2 text-muted-foreground [&_svg]:size-4",
    className,
  )}
  {...rest}
>
  {@render children?.()}
</div>
