<script lang="ts">
  // The segmented control of the LiteSpec shared UI package: the one choice
  // of two to four Claimwick views, such as the expense list presets. The
  // native radios keep arrow-key movement; the labels read as one joined row.
  import type { Label } from "../types";

  type Props = {
    label: Label;
    name: string;
    value: string;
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
  <div class="flex flex-wrap items-center gap-2">
    {#each options as option (option.value)}
      <label
        class="inline-flex h-9 cursor-pointer items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none transition-colors focus-within:ring-2 focus-within:ring-ring {option.value === value
          ? 'bg-secondary text-secondary-foreground'
          : 'text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground'}"
      >
        <input
          type="radio"
          {name}
          value={option.value}
          checked={option.value === value}
          {disabled}
          onchange={() => onSelect(option.value)}
          class="sr-only"
        />
        {option.label}
      </label>
    {/each}
  </div>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</fieldset>
