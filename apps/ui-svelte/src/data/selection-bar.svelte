<script lang="ts">
  // The selection bar of the LiteSpec shared UI package: the sentence saying
  // how many table rows are selected with the actions that run on them. The
  // route passes the translated summary and the actions; this component adds
  // no words of its own.
  import type { Command, Label } from "../types";
  import Button from "../fields/button.svelte";

  type Props = {
    summary: Label;
    actions: Command[];
    clear?: Command | undefined;
  };

  let { summary, actions, clear }: Props = $props();
</script>

<div
  role="toolbar"
  aria-label={summary}
  class="flex flex-wrap items-center justify-between gap-2 rounded-md border border-border bg-muted px-4 py-2"
>
  <p class="text-sm font-medium tabular-nums">{summary}</p>
  <div class="flex flex-wrap items-center gap-2">
    {#each actions as action (action.label)}
      <Button
        label={action.label}
        href={action.href}
        onSelect={action.onSelect}
        tone={action.tone ?? "secondary"}
        size="compact"
        disabled={action.disabled ?? false}
      />
    {/each}
    {#if clear}
      <Button
        label={clear.label}
        href={clear.href}
        onSelect={clear.onSelect}
        tone={clear.tone ?? "secondary"}
        size="compact"
        disabled={clear.disabled ?? false}
      />
    {/if}
  </div>
</div>
