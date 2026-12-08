<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    class: className = "",
    children,
    ...rest
  }: {
    variant?: "default" | "destructive";
    class?: string;
    children?: Snippet;
  } = $props();
</script>

<div
  data-slot="alert"
  role="alert"
  class={cn(
    "relative grid w-full gap-0.5 rounded-lg border px-4 py-3 text-sm [&>svg]:absolute [&>svg]:top-4 [&>svg]:left-4 [&>svg~*]:pl-7",
    variant === "destructive"
      ? "border-destructive/50 text-destructive [&>svg]:text-destructive"
      : "bg-card text-card-foreground",
    className,
  )}
  {...rest}
>
  {@render children?.()}
</div>
