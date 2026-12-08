<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLThAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string | undefined; children?: Snippet } & HTMLThAttributes = $props();
</script>

<th
  data-slot="table-head"
  class={cn("h-10 px-2 text-left align-middle font-medium text-muted-foreground", className)}
  {...rest}
>
  {@render children?.()}
</th>
