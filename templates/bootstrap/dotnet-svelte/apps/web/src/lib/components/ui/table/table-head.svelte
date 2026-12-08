<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<th
  data-slot="table-head"
  class={cn("h-10 px-2 text-left align-middle font-medium text-muted-foreground", className)}
  {...rest}
>
  {@render children?.()}
</th>
