<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<caption data-slot="table-caption" class={cn("mt-4 text-sm text-muted-foreground", className)} {...rest}>
  {@render children?.()}
</caption>
