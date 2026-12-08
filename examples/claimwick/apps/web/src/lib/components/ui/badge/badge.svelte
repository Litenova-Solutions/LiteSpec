<script lang="ts">
  import { cn } from "#lib/utils.js";
  import { badgeVariants, type BadgeVariant } from "./variants.js";
  import type { HTMLAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    class: className = "",
    children,
    ...rest
  }: {
    variant?: BadgeVariant;
    class?: string | undefined;
    children?: Snippet;
  } & HTMLAttributes<HTMLSpanElement> = $props();
</script>

<span
  data-slot="badge"
  class={cn(
    "inline-flex items-center gap-1 rounded-md border px-2 py-0.5 text-xs font-medium whitespace-nowrap transition-colors [&_svg]:size-3",
    badgeVariants[variant],
    className,
  )}
  {...rest}
>
  {@render children?.()}
</span>
