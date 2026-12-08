<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<summary
  data-slot="dropdown-menu-trigger"
  class={cn("inline-flex cursor-pointer list-none items-center justify-center [&::-webkit-details-marker]:hidden", className)}
  {...rest}
>
  {@render children?.()}
</summary>
