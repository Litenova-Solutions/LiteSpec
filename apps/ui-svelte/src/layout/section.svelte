<script lang="ts">
  // The section of the LiteSpec shared UI package: the one flat surface a
  // card may be, with its heading, description, action, and footer. A route
  // never nests a section inside another section; two labeled groups share
  // one section through a subsection divider.
  import type { Snippet } from "svelte";
  import type { Command, Label } from "../types";
  import Button from "../fields/button.svelte";

  type Props = {
    heading: Label;
    description?: Label | undefined;
    action?: Command | undefined;
    footer?: Label | undefined;
    children: Snippet;
  };

  let { heading, description, action, footer, children }: Props = $props();
</script>

<section aria-label={heading} class="grid gap-4 rounded-md border border-border bg-card p-6">
  <div class="flex flex-wrap items-center justify-between gap-2">
    <h2 class="text-lg font-medium">{heading}</h2>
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
  {#if description !== undefined && description !== ""}
    <p class="text-sm text-muted-foreground">{description}</p>
  {/if}
  {@render children()}
  {#if footer !== undefined && footer !== ""}
    <p class="border-t border-border pt-4 text-sm text-muted-foreground">{footer}</p>
  {/if}
</section>
