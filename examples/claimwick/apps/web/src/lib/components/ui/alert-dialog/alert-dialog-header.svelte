<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLAttributes } from "svelte/elements";
  import type { Snippet } from "svelte";

  let {
    ref = $bindable(null),
    class: className = "",
    children,
    ...restProps
  }: HTMLAttributes<HTMLDivElement> & {
    ref?: HTMLDivElement | null;
    children?: Snippet;
    class?: string;
  } = $props();
</script>

<div
  bind:this={ref}
  data-slot="alert-dialog-header"
  class={cn("flex flex-col gap-2 text-center sm:text-start", className)}
  {...restProps}
>
  {@render children?.()}
</div>
