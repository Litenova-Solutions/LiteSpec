<script lang="ts">
  // The radio group of the LiteSpec shared UI package: the one choice of a
  // short Claimwick list such as how an expense is approved. The native radios
  // share one name, so the route reads a single value for the whole group.
  import type { Label } from "../types";

  type Props = {
    label: Label;
    name: string;
    value: string | null;
    options: { value: string; label: Label }[];
    onSelect: (value: string) => void;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
  };

  let { label, name, value, options, onSelect, hint, error, disabled = false }: Props = $props();
</script>

<fieldset class="grid gap-1 text-sm" {disabled}>
  <legend class="font-medium">{label}</legend>
  <div class="grid gap-2">
    {#each options as option (option.value)}
      <label class="flex cursor-pointer items-start gap-2">
        <input
          type="radio"
          {name}
          value={option.value}
          checked={option.value === value}
          {disabled}
          onchange={() => onSelect(option.value)}
          class="mt-0.5 h-4 w-4 shrink-0 border-input accent-primary outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
        />
        <span>{option.label}</span>
      </label>
    {/each}
  </div>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</fieldset>
