<script lang="ts">
  // The money field of the LiteSpec shared UI package: the amount input with
  // its currency prefix, such as the dollar sign before a Claimwick expense
  // amount. The prefix is text beside the input; the amount keeps tabular numerals.
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    currency: Label;
    value: string;
    onInput: (value: string) => void;
    placeholder?: Label | undefined;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
  };

  let {
    id,
    label,
    currency,
    value,
    onInput,
    placeholder,
    hint,
    error,
    disabled = false,
    required = false,
  }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  <div
    class="flex h-9 w-full items-center gap-2 rounded-md border border-input bg-background px-4 py-2 outline-none focus-within:ring-2 focus-within:ring-ring {disabled
      ? 'pointer-events-none opacity-50'
      : ''}"
  >
    <span aria-hidden="true" class="text-sm text-muted-foreground">{currency}</span>
    <input
      {id}
      type="text"
      inputmode="decimal"
      {value}
      {disabled}
      {required}
      placeholder={placeholder ?? undefined}
      oninput={(event) => onInput(event.currentTarget.value)}
      class="w-full bg-transparent text-sm tabular-nums outline-none"
    />
  </div>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
