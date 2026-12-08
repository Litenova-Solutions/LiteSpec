<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<div data-slot="sidebar-content" class={cn("flex min-h-0 flex-1 flex-col gap-2 overflow-y-auto", className)} {...rest}>
  {@render children?.()}
</div>
