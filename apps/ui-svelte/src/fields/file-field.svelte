<script lang="ts">
  // The file field of the LiteSpec shared UI package: the labelled file input
  // with a drop zone for a Claimwick fact such as a receipt photo on an
  // expense. Dropping files reports them the same way choosing them does, and
  // the zone stays reachable by keyboard through the real file input.
  import type { Label } from "../types";

  type Props = {
    id: string;
    label: Label;
    dropPrompt: Label;
    chosenLabel: Label;
    onFiles: (files: File[]) => void;
    hint?: Label | undefined;
    error?: Label | undefined;
    accept?: string | undefined;
    multiple?: boolean | undefined;
    disabled?: boolean | undefined;
  };

  let {
    id,
    label,
    dropPrompt,
    chosenLabel,
    onFiles,
    hint,
    error,
    accept,
    multiple = false,
    disabled = false,
  }: Props = $props();

  let chosen: string[] = $state([]);
  let dragging = $state(false);

  function report(files: File[]): void {
    chosen = files.map((file) => file.name);
    onFiles(files);
  }

  function handleChoose(event: Event): void {
    const input = event.currentTarget as HTMLInputElement;
    report(Array.from(input.files ?? []));
    input.value = "";
  }

  function handleDrop(event: DragEvent): void {
    event.preventDefault();
    dragging = false;
    if (disabled) return;
    report(Array.from(event.dataTransfer?.files ?? []));
  }
</script>

<div class="grid gap-1 text-sm">
  <label for={id} class="font-medium">{label}</label>
  <div
    role="group"
    aria-label={dropPrompt}
    ondragover={(event) => {
      event.preventDefault();
      if (!disabled) dragging = true;
    }}
    ondragleave={() => {
      dragging = false;
    }}
    ondrop={handleDrop}
    class="grid gap-1 rounded-md border border-dashed border-input bg-background px-4 py-2 outline-none focus-within:ring-2 focus-within:ring-ring {dragging
      ? 'border-primary'
      : ''} {disabled ? 'pointer-events-none opacity-50' : ''}"
  >
    <p class="text-sm text-muted-foreground">{dropPrompt}</p>
    <input
      {id}
      type="file"
      accept={accept ?? undefined}
      {multiple}
      {disabled}
      onchange={handleChoose}
      class="text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring disabled:pointer-events-none disabled:opacity-50"
    />
    {#if chosen.length > 0}
      <p class="text-sm"><span class="font-medium">{chosenLabel}:</span> {chosen.join(", ")}</p>
    {/if}
  </div>
  {#if error !== undefined}
    <p role="alert" class="text-sm text-destructive">{error}</p>
  {:else if hint !== undefined}
    <p class="text-sm text-muted-foreground">{hint}</p>
  {/if}
</div>
