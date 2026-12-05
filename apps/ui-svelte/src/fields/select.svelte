<script lang="ts">
  // The select of the LiteSpec shared UI package: the closed choice of one
  // Claimwick option such as an expense state. An option with an empty value
  // clears the choice; every option and label arrives translated from the route.
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    value: string | null;
    options: { value: string; label: Label }[];
    onSelect: (value: string | null) => void;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
  };

  let {
    id,
    label,
    value,
    options,
    onSelect,
    hint,
    error,
    disabled = false,
    required = false,
  }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  <select
    {id}
    {disabled}
    {required}
    value={value ?? ""}
    onchange={(event) => onSelect(event.currentTarget.value === "" ? null : event.currentTarget.value)}
    class="h-9 w-full rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
  >
    {#each options as option (option.value)}
      <option value={option.value}>{option.label}</option>
    {/each}
  </select>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
