<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<nav data-slot="breadcrumb" aria-label="breadcrumb" class={cn("", className)} {...rest}>
  {@render children?.()}
</nav>
