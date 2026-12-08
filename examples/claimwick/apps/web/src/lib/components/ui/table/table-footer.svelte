<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<tfoot data-slot="table-footer" class={cn("[&_tr]:border-t", className)} {...rest}>
  {@render children?.()}
</tfoot>
