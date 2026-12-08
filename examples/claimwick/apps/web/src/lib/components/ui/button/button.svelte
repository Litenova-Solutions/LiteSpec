<script lang="ts">
  import { cn } from "#lib/utils.js";
  import { buttonVariants, type ButtonSize, type ButtonVariant } from "./variants.js";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    size = "default",
    href,
    type = "button",
    disabled = false,
    onclick,
    class: className = "",
    children,
    ...rest
  }: {
    variant?: ButtonVariant;
    size?: ButtonSize;
    href?: string | null | undefined;
    type?: "button" | "submit" | "reset";
    disabled?: boolean | null | undefined;
    onclick?: ((event: MouseEvent) => void) | undefined;
    class?: string | undefined;
    children?: Snippet;
    "aria-label"?: string | null | undefined;
  } = $props();
</script>

{#if href != null && !disabled}
  <a data-slot="button" {href} class={cn(buttonVariants({ variant, size }), className)} {onclick} {...rest}>
    {@render children?.()}
  </a>
{:else}
  <button
    data-slot="button"
    {type}
    disabled={disabled ?? undefined}
    class={cn(buttonVariants({ variant, size }), className)}
    {onclick}
    {...rest}
  >
    {@render children?.()}
  </button>
{/if}
