<script lang="ts">
  import { cn } from "#lib/utils.js";
  import {
    buttonVariants,
    type ButtonSize,
    type ButtonVariant,
  } from "#lib/components/ui/button/variants.js";
  import { getAlertDialogState } from "./context.js";
  import type { Snippet } from "svelte";

  let {
    variant = "outline",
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
    child?: Snippet<[{ props: { disabled: boolean; onclick: () => void } }]>;
    children?: Snippet;
  } = $props();

  const dialog = getAlertDialogState();

  function handleClick(event: MouseEvent): void {
    if (onclick !== undefined) {
      onclick(event);
      return;
    }
    dialog.requestClose();
  }
</script>

{#if child !== undefined}
  {@render child({ props: { disabled, onclick: () => dialog.requestClose() } })}
{:else}
  <button
    type="button"
    data-slot="alert-dialog-cancel"
    class={cn(buttonVariants({ variant, size }), className)}
    {disabled}
    onclick={handleClick}
  >
    {@render children?.()}
  </button>
{/if}
