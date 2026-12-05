<script lang="ts">
  // The textarea of the LiteSpec shared UI package: the multi-line input for
  // a longer Claimwick fact such as an expense note. The route passes the
  // value with its translated label, hint, and error; this control grows with rows.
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
    rows?: number | undefined;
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
    rows = 3,
  }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  <textarea
    {id}
    {rows}
    {value}
    {disabled}
    {required}
    placeholder={placeholder ?? undefined}
    oninput={(event) => onInput(event.currentTarget.value)}
    class="min-h-9 w-full rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
  ></textarea>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
