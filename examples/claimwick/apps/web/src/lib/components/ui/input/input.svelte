<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { HTMLInputAttributes } from "svelte/elements";

  let {
    ref = $bindable(null),
    value = $bindable(),
    type,
    class: className = "",
    "data-slot": dataSlot = "input",
    ...restProps
  }: HTMLInputAttributes & {
    ref?: HTMLInputElement | null;
    class?: string;
    value?: string | number | string[] | null | undefined;
  } = $props();
</script>

<input
  bind:this={ref}
  data-slot={dataSlot}
  class={cn(
    "border-input bg-background selection:bg-primary selection:text-primary-foreground ring-offset-background placeholder:text-muted-foreground flex h-9 w-full min-w-0 rounded-md border px-3 py-1 text-base shadow-xs transition-colors outline-none disabled:cursor-not-allowed disabled:opacity-50 md:text-sm",
    "focus-visible:border-ring focus-visible:ring-ring/50 focus-visible:ring-[3px]",
    "aria-invalid:ring-destructive/20 aria-invalid:border-destructive",
    className,
  )}
  {type}
  bind:value
  {...restProps}
/>
