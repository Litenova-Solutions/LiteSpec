<script lang="ts">
  // The empty state of the LiteSpec shared UI package: the sentence a list
  // shows when its query returns no rows, with room for the action that
  // would fill it. The route passes the sentence; this component adds no words.
  import type { Command, Label } from "../types";
  import Button from "../fields/button.svelte";

  type Props = {
    title: Label;
    body?: Label | undefined;
    action?: Command | undefined;
  };

  let { title, body, action }: Props = $props();
</script>

<div class="grid justify-items-center gap-4 px-4 py-6 text-center">
  <div class="grid gap-1">
    <p class="text-sm font-medium">{title}</p>
    {#if body !== undefined}
      <p class="text-sm text-muted-foreground">{body}</p>
    {/if}
  </div>
  {#if action}
    <Button
      label={action.label}
      href={action.href}
      onSelect={action.onSelect}
      tone={action.tone ?? "secondary"}
      disabled={action.disabled ?? false}
    />
  {/if}
</div>
