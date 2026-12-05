<script lang="ts">
  // The answer of the LiteSpec shared UI package: the assistant answer card
  // of the companion region, with the question it answers, the body, the
  // required source chips, and the optional follow-up commands. The route
  // owns every word; this component adds none of its own.
  import type { Command, Label, SourceRef } from "../types";
  import Button from "../fields/button.svelte";

  type Props = {
    question?: Label | undefined;
    body: Label;
    sources: SourceRef[];
    suggestions?: Command[] | undefined;
    sourcesLabel?: Label | undefined;
  };

  let { question, body, sources, suggestions, sourcesLabel }: Props = $props();
</script>

<div class="grid gap-2 rounded-md border border-border bg-card px-4 py-2 text-card-foreground">
  {#if question !== undefined && question !== ""}
    <p class="text-sm font-medium">{question}</p>
  {/if}
  <p class="text-sm">{body}</p>
  {#if sources.length > 0}
    <div class="flex flex-wrap items-center gap-2">
      {#if sourcesLabel !== undefined && sourcesLabel !== ""}
        <span class="text-xs text-muted-foreground">{sourcesLabel}</span>
      {/if}
      {#each sources as src (src.href + src.label)}
        <a
          href={src.href}
          class="inline-flex items-center whitespace-nowrap rounded-full border border-border bg-secondary px-2 py-0.5 text-xs text-secondary-foreground outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring"
          >{src.label}</a
        >
      {/each}
    </div>
  {/if}
  {#if suggestions !== undefined && suggestions.length > 0}
    <div class="flex flex-wrap items-center gap-2">
      {#each suggestions as suggestion, index (suggestion.label + String(index))}
        <Button
          label={suggestion.label}
          href={suggestion.href}
          onSelect={suggestion.onSelect}
          tone={suggestion.tone ?? "secondary"}
          disabled={suggestion.disabled ?? false}
        />
      {/each}
    </div>
  {/if}
</div>
