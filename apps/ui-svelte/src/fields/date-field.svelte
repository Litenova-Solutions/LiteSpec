<script lang="ts">
  // The date field of the LiteSpec shared UI package: the calendar date input
  // for a Claimwick fact such as the day an expense was spent. The value is
  // the calendar date in year-month-day order; the digits keep tabular numerals.
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    value: string;
    onInput: (value: string) => void;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
    min?: string | undefined;
    max?: string | undefined;
  };

  let {
    id,
    label,
    value,
    onInput,
    hint,
    error,
    disabled = false,
    required = false,
    min,
    max,
  }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  <input
    {id}
    type="date"
    {value}
    {disabled}
    {required}
    min={min ?? undefined}
    max={max ?? undefined}
    oninput={(event) => onInput(event.currentTarget.value)}
    class="h-9 w-full rounded-md border border-input bg-background px-4 py-2 text-sm tabular-nums outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
  />
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
