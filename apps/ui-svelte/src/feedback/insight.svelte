<script lang="ts">
  // The insight of the LiteSpec shared UI package: the compact inline block
  // a card uses for one assisted finding, with its mark, label, body, and
  // the required source chips below. The route owns every word except the
  // default mark.
  import type { Label, SourceRef } from "../types";

  type Props = {
    label: Label;
    body: Label;
    sources: SourceRef[];
    badge?: Label | undefined;
  };

  let { label, body, sources, badge = "AI" }: Props = $props();
</script>

<div class="grid gap-2 border-t border-border pt-4">
  <p class="flex items-center gap-2 text-sm">
    <span
      aria-hidden="true"
      class="flex h-6 w-6 flex-none items-center justify-center rounded-full border border-border bg-secondary text-xs font-medium text-secondary-foreground"
      >{badge}</span
    >
    <strong class="font-medium text-foreground">{label}</strong>
  </p>
  <p class="text-sm text-muted-foreground">{body}</p>
  {#if sources.length > 0}
    <div class="flex flex-wrap items-center gap-2">
      {#each sources as src (src.href + src.label)}
        <a
          href={src.href}
          class="inline-flex items-center whitespace-nowrap rounded-full border border-border bg-secondary px-2 py-0.5 text-xs text-secondary-foreground outline-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring"
          >{src.label}</a
        >
      {/each}
    </div>
  {/if}
</div>
