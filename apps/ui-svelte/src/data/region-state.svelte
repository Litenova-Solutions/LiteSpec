<script lang="ts">
  // The region state of the LiteSpec shared UI package: the loading skeleton,
  // the error with retry, the forbidden notice, and the region content once
  // it is ready. The route passes the region state and the sentences; this
  // component adds only the shared loading and retry words.
  import type { Snippet } from "svelte";
  import type { Label, LoadState } from "../types";
  import Button from "../fields/button.svelte";
  import { uiLabels } from "../labels";

  type Props = {
    state: LoadState | "forbidden";
    errorText: Label;
    forbiddenText: Label;
    onRetry?: (() => void) | undefined;
    children: Snippet;
  };

  let { state, errorText, forbiddenText, onRetry, children }: Props = $props();

  const labels = uiLabels();
</script>

{#if state === "loading"}
  <div class="grid gap-2">
    <p role="status" class="text-sm text-muted-foreground">{labels.loading}</p>
    <div aria-hidden="true" class="grid gap-2">
      <div class="h-9 animate-pulse rounded-md bg-muted"></div>
      <div class="h-9 animate-pulse rounded-md bg-muted"></div>
      <div class="h-9 animate-pulse rounded-md bg-muted"></div>
    </div>
  </div>
{:else if state === "error"}
  <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
    <p role="alert" class="text-sm text-muted-foreground">{errorText}</p>
    {#if onRetry}
      <Button label={labels.retry} onSelect={onRetry} tone="secondary" />
    {/if}
  </div>
{:else if state === "forbidden"}
  <div class="grid justify-items-center gap-4 px-4 py-6 text-center">
    <p role="alert" class="text-sm text-muted-foreground">{forbiddenText}</p>
  </div>
{:else}
  {@render children()}
{/if}
