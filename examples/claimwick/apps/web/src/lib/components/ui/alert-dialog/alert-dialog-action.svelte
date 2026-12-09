<script lang="ts">
  import { cn } from "#lib/utils.js";
  import {
    buttonVariants,
    type ButtonSize,
    type ButtonVariant,
  } from "#lib/components/ui/button/variants.js";
  import type { Snippet } from "svelte";

  let {
    variant = "default",
    size = "default",
    disabled = false,
    class: className = "",
    onclick,
    child,
    children,
  }: {
    variant?: ButtonVariant;
    size?: ButtonSize;
    disabled?: boolean;
    class?: string;
    onclick?: (event: MouseEvent) => void;
    child?: Snippet<[{ props: { disabled: boolean } }]>;
    children?: Snippet;
  } = $props();
</script>

{#if child !== undefined}
  {@render child({ props: { disabled } })}
{:else}
  <button
    type="button"
    data-slot="alert-dialog-action"
    class={cn(buttonVariants({ variant, size }), className)}
    {disabled}
    {onclick}
  >
    {@render children?.()}
  </button>
{/if}
