<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<div data-slot="empty-content" class={cn("flex flex-col items-center gap-2", className)} {...rest}>
  {@render children?.()}
</div>
