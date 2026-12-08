<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    class: className = "",
    children,
    ...rest
  }: {
    variant?: "default" | "secondary" | "destructive" | "outline";
    class?: string;
    children?: Snippet;
  } = $props();

  const variants = {
    default: "border-transparent bg-primary text-primary-foreground hover:bg-primary/80",
    secondary: "border-transparent bg-secondary text-secondary-foreground hover:bg-secondary/80",
    destructive: "border-transparent bg-destructive text-destructive-foreground hover:bg-destructive/80",
    outline: "text-foreground",
  };
</script>

<span
  data-slot="badge"
  class={cn(
    "inline-flex items-center gap-1 rounded-md border px-2 py-0.5 text-xs font-medium whitespace-nowrap transition-colors [&_svg]:size-3",
    variants[variant],
    className,
  )}
  {...rest}
>
  {@render children?.()}
</span>
