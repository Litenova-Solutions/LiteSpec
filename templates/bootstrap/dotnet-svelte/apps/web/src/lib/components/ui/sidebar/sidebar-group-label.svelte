<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<div data-slot="sidebar-group-label" class={cn("px-2 text-xs font-medium text-muted-foreground", className)} {...rest}>
  {@render children?.()}
</div>
