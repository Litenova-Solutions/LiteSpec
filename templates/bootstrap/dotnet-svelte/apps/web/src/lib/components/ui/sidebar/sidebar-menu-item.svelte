<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<li data-slot="sidebar-menu-item" class={cn("", className)} {...rest}>
  {@render children?.()}
</li>
