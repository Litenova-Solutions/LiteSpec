<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<ul data-slot="sidebar-menu" class={cn("flex flex-col gap-1", className)} {...rest}>
  {@render children?.()}
</ul>
