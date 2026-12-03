<script lang="ts">
  // The text field of the LiteSpec shared UI package: the one-line input for
  // a short Claimwick fact such as an expense title. The route passes the
  // value with its translated label, hint, and error; this control is 36px tall.
  import type { FullAutoFill } from "svelte/elements";
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    value: string;
    onInput: (value: string) => void;
    placeholder?: Label | undefined;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
    type?: "text" | "search" | "email" | "tel" | "url" | "password" | undefined;
    autocomplete?: string | undefined;
    inputmode?: "text" | "numeric" | "decimal" | "email" | "tel" | "url" | "search" | undefined;
  };

  let {
    id,
    label,
    value,
    onInput,
    placeholder,
    hint,
    error,
    disabled = false,
    required = false,
    type = "text",
    autocomplete,
    inputmode,
  }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  <input
    {id}
    {type}
    {value}
    {disabled}
    {required}
    autocomplete={(autocomplete ?? undefined) as FullAutoFill | undefined}
    inputmode={inputmode ?? undefined}
    placeholder={placeholder ?? undefined}
    oninput={(event) => onInput(event.currentTarget.value)}
    class="h-9 w-full rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
  />
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
