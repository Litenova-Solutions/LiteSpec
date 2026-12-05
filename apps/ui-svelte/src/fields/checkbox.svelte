<script lang="ts">
  // The checkbox of the LiteSpec shared UI package: the yes-or-no answer to
  // one Claimwick question such as whether an expense is reimbursable. The
  // route passes the checked answer with its translated label and hint.
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    checked: boolean;
    onChange: (checked: boolean) => void;
    hint?: Label | undefined;
    error?: Label | undefined;
    disabled?: boolean | undefined;
    required?: boolean | undefined;
  };

  let {
    id,
    label,
    checked,
    onChange,
    hint,
    error,
    disabled = false,
    required = false,
  }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="flex cursor-pointer items-start gap-2">
    <input
      {id}
      type="checkbox"
      {checked}
      {disabled}
      {required}
      onchange={(event) => onChange(event.currentTarget.checked)}
      class="mt-0.5 h-4 w-4 shrink-0 rounded border-input accent-primary outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
    />
    <span class="font-medium">{label}</span>
  </label>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
