<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<ol data-slot="breadcrumb-list" class={cn("flex flex-wrap items-center gap-1.5 text-sm break-words text-muted-foreground", className)} {...rest}>
  {@render children?.()}
</ol>
