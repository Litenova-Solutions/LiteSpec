<script lang="ts">
  // The outcome page type of the LiteSpec shared UI package: the confirmation
  // frame with the sentence stating what happened and the one command to the
  // next screen. The route passes one outcome region per prop; it never passes
  // layout. The next command is the single primary of its action bar.
  import type { Command, Label, LoadState } from "../types";
  import ActionBar from "../layout/action-bar.svelte";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";

  type Props = {
    title: Label;
    sentence: Label;
    next?: Command | undefined;
    state: LoadState;
    errorText: Label;
    onRetry?: (() => void) | undefined;
  };

  let { title, sentence, next, state: loadState, errorText, onRetry }: Props = $props();

  // The load prop keeps the contract name `state`; the local alias leaves the
  // `$state` rune unambiguous to the compiler.
  const labels = uiLabels();
</script>

<div data-page-type="OutcomePage" class="ui-page-regions mx-auto grid w-full max-w-3xl px-4 py-8">
  <section aria-label={title} class="grid gap-4 rounded-md border border-border bg-card p-6">
    <h1 class="text-2xl font-medium">{title}</h1>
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
      <p class="text-sm text-muted-foreground">{sentence}</p>
      {#if next !== undefined}
        <ActionBar>
          <Button
            label={next.label}
            href={next.href}
            onSelect={next.onSelect}
            tone={next.tone ?? "primary"}
            disabled={next.disabled ?? false}
          />
        </ActionBar>
      {/if}
    {/if}
  </section>
</div>
