<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } & HTMLAttributes<HTMLTableRowElement> = $props();
</script>

<tr
  data-slot="table-row"
  class={cn("border-b transition-colors hover:bg-muted/50 data-[state=selected]:bg-muted", className)}
  {...rest}
>
  {@render children?.()}
</tr>
