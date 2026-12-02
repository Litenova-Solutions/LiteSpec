<script lang="ts">
  // The switch of the LiteSpec shared UI package: the on-or-off answer to one
  // Claimwick question such as whether an expense is urgent. The label wraps
  // the control, so the reader toggles the answer by naming it.
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    checked: boolean;
    onChange: (checked: boolean) => void;
    hint?: Label | undefined;
    disabled?: boolean | undefined;
  };

  let { id, label, checked, onChange, hint, disabled = false }: Props = $props();
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="flex cursor-pointer items-center justify-between gap-2">
    <span class="font-medium">{label}</span>
    <input
      {id}
      type="checkbox"
      role="switch"
      aria-checked={checked}
      {checked}
      {disabled}
      onchange={(event) => onChange(event.currentTarget.checked)}
      class="peer sr-only"
    />
    <span
      aria-hidden="true"
      class="flex h-5 w-9 shrink-0 items-center rounded-full px-0.5 transition-colors peer-focus-visible:ring-2 peer-focus-visible:ring-ring {checked
        ? 'justify-end bg-primary'
        : 'justify-start bg-input'} {disabled ? 'pointer-events-none opacity-50' : ''}"
    >
      <span class="block h-4 w-4 rounded-full bg-background"></span>
    </span>
  </label>
  {#if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
