<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<span data-slot="breadcrumb-page" role="link" aria-disabled="true" aria-current="page" class={cn("font-normal text-foreground", className)} {...rest}>
  {@render children?.()}
</span>
