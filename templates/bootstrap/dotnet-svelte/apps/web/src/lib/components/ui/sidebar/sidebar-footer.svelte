<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<div data-slot="sidebar-footer" class={cn("flex flex-col gap-2", className)} {...rest}>
  {@render children?.()}
</div>
