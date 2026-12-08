<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<div data-slot="sidebar-group-content" class={cn("flex flex-col gap-1", className)} {...rest}>
  {@render children?.()}
</div>
