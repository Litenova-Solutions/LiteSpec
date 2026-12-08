<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    href,
    class: className = "",
    children,
    ...rest
  }: {
    href: string;
    class?: string;
    children?: Snippet;
  } = $props();
</script>

<a data-slot="breadcrumb-link" {href} class={cn("transition-colors hover:text-foreground", className)} {...rest}>
  {@render children?.()}
</a>
