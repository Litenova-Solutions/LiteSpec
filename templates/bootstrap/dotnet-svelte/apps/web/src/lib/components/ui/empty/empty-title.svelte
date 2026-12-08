<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<p data-slot="empty-title" class={cn("text-sm font-medium", className)} {...rest}>
  {@render children?.()}
</p>
