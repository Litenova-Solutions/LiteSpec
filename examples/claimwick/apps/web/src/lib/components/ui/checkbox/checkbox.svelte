<script lang="ts">
  import { cn } from "#lib/utils.js";
  import CheckIcon from "@lucide/svelte/icons/check";
  import MinusIcon from "@lucide/svelte/icons/minus";
  import type { HTMLButtonAttributes } from "svelte/elements";

  let {
    checked = false,
    indeterminate = false,
    disabled = false,
    onCheckedChange,
    class: className = "",
    ...rest
  }: {
    checked?: boolean;
    indeterminate?: boolean;
    disabled?: boolean;
    onCheckedChange?: (checked: boolean) => void;
    class?: string;
  } & HTMLButtonAttributes = $props();

  function toggle(): void {
    if (disabled) return;
    onCheckedChange?.(!checked);
  }
</script>

<button
  data-slot="checkbox"
  type="button"
  role="checkbox"
  aria-checked={indeterminate ? "mixed" : checked ? "true" : "false"}
  data-state={checked || indeterminate ? "checked" : "unchecked"}
  disabled={disabled ? true : undefined}
  class={cn(
    "peer size-4 shrink-0 rounded-sm border border-primary shadow focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:cursor-not-allowed disabled:opacity-50 data-[state=checked]:bg-primary data-[state=checked]:text-primary-foreground",
    className,
  )}
  onclick={toggle}
  {...rest}
>
  {#if indeterminate}
    <MinusIcon class="size-3.5" aria-hidden="true" />
  {:else if checked}
    <CheckIcon class="size-3.5" aria-hidden="true" />
  {/if}
</button>
