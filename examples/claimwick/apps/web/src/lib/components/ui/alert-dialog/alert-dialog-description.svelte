<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let {
    ref = $bindable(null),
    class: className = "",
    children,
    ...restProps
  }: HTMLAttributes<HTMLParagraphElement> & {
    ref?: HTMLParagraphElement | null;
    children?: Snippet;
    class?: string;
  } = $props();
</script>

<p
  bind:this={ref}
  data-slot="alert-dialog-description"
  class={cn("text-muted-foreground text-sm", className)}
  {...restProps}
>
  {@render children?.()}
</p>
