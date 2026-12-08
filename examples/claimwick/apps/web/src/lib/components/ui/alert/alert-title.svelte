<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<h5 data-slot="alert-title" class={cn("col-start-2 line-clamp-1 min-h-4 font-medium tracking-tight", className)} {...rest}>
  {@render children?.()}
</h5>
