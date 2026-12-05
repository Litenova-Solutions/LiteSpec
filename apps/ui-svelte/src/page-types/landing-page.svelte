<script lang="ts">
  // The landing page type of the LiteSpec shared UI package: the header with
  // the opening sentence, one frame per entry point each with its one primary
  // call to action, and the closing sentence. The route passes one landing
  // region per prop; it never passes layout. The opening sentence is the
  // hero, so it stays plain text and the entry frames stay within the section
  // budget.
  import type { Command, Label, LoadState } from "../types";
  import ActionBar from "../layout/action-bar.svelte";
  import Section from "../layout/section.svelte";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";

  type EntryPoint = {
    key: string;
    title: Label;
    description?: Label | undefined;
    command: Command;
  };

  type Props = {
    title: Label;
    description?: Label | undefined;
    entryPoints: EntryPoint[];
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let {
    title,
    description,
    entryPoints,
    state: loadState,
    errorText,
    onRetry,
  }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();
</script>

<div data-page-type="LandingPage" class="ui-page-regions mx-auto grid w-full max-w-7xl px-4 py-8">
  <header class="grid gap-4">
    <h1 class="text-2xl font-medium">{title}</h1>
    {#if description !== undefined && description !== ""}
      <p class="text-sm text-muted-foreground">{description}</p>
    {/if}
  </header>
  {#if loadState === "loading"}
    <p role="status" class="py-6 text-sm text-muted-foreground">{labels.loading}</p>
  {:else if loadState === "error"}
    <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
      <p role="alert" class="text-sm text-muted-foreground">{errorText}</p>
      {#if onRetry}
        <Button label={labels.retry} onSelect={onRetry} tone="secondary" />
      {/if}
    </div>
  {:else}
    {#each entryPoints as entry (entry.key)}
      <Section heading={entry.title} description={entry.description}>
        <ActionBar>
          <Button
            label={entry.command.label}
            href={entry.command.href}
            onSelect={entry.command.onSelect}
            tone={entry.command.tone ?? "primary"}
            disabled={entry.command.disabled ?? false}
          />
        </ActionBar>
      </Section>
    {/each}
  {/if}
</div>
