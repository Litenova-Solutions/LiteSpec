<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    disabled = false,
    onclick,
    class: className = "",
    children,
    ...rest
  }: {
    variant?: "default" | "destructive";
    disabled?: boolean | undefined;
    onclick?: ((event: MouseEvent) => void) | undefined;
    class?: string | undefined;
    children?: Snippet;
  } = $props();
</script>

<div
  data-slot="dropdown-menu-item"
  data-variant={variant === "destructive" ? "destructive" : undefined}
  role="menuitem"
  tabindex={disabled ? undefined : 0}
  aria-disabled={disabled ? "true" : undefined}
  class={cn(
    "relative flex cursor-pointer items-center gap-2 rounded-sm px-2 py-1.5 text-sm outline-none select-none [&_a]:flex [&_a]:w-full [&_a]:items-center [&_a]:no-underline [&_a]:hover:underline",
    disabled && "pointer-events-none opacity-50",
    variant === "destructive" ? "text-destructive" : "text-foreground",
    className,
  )}
  onclick={disabled ? undefined : onclick}
  {...rest}
>
  {@render children?.()}
</div>
