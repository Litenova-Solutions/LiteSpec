<script lang="ts">
  // The timeline of the LiteSpec shared UI package: the dated entries of one
  // record in the order the route passes them. Each entry carries its ISO 8601
  // date, drawn by DateTime, with its title and its optional description.
  import type { Label } from "../types";
  import DateTime from "../values/date-time.svelte";

  type Entry = {
    key: string;
    date: string;
    title: Label;
    description?: Label | undefined;
  };

  type Props = {
    title: Label;
    entries: Entry[];
    withTime?: boolean | undefined;
  };

  let { title, entries, withTime = false }: Props = $props();
</script>

<section class="grid gap-4">
  <h2 class="text-lg font-medium">{title}</h2>
  <ol class="grid gap-4">
    {#each entries as entry (entry.key)}
      <li class="grid gap-1 border-l-2 border-border pl-4">
        <p class="text-sm text-muted-foreground"><DateTime value={entry.date} {withTime} /></p>
        <p class="text-sm font-medium">{entry.title}</p>
        {#if entry.description !== undefined && entry.description !== ""}
          <p class="text-sm text-muted-foreground">{entry.description}</p>
        {/if}
      </li>
    {/each}
  </ol>
</section>
