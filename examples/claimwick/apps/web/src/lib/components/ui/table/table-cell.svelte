<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLTdAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } & HTMLTdAttributes = $props();
</script>

<td data-slot="table-cell" class={cn("p-2 align-middle", className)} {...rest}>
  {@render children?.()}
</td>
