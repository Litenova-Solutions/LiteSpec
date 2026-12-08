<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<div data-slot="empty" class={cn("flex flex-col items-center gap-4 py-10 text-center", className)} {...rest}>
  {@render children?.()}
</div>
