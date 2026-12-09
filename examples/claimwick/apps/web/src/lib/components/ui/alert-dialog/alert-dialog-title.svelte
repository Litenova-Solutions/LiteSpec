<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let {
    ref = $bindable(null),
    class: className = "",
    children,
    ...restProps
  }: HTMLAttributes<HTMLHeadingElement> & {
    ref?: HTMLHeadingElement | null;
    children?: Snippet;
    class?: string;
  } = $props();
</script>

<h2
  bind:this={ref}
  data-slot="alert-dialog-title"
  class={cn("text-lg font-semibold", className)}
  {...restProps}
>
  {@render children?.()}
</h2>
