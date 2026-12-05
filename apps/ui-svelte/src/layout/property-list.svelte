<script lang="ts">
  // The property list of the LiteSpec shared UI package: aligned key and
  // value columns with tabular numerals, so amounts scan down instead of
  // jumping. The route passes the labels and values; this component adds
  // no words of its own.
  import type { Label } from "../types";

  type Item = {
    key: string;
    label: Label;
    value: Label;
  };

  type Props = {
    items: Item[];
  };

  let { items }: Props = $props();
</script>

<dl class="grid gap-2">
  {#each items as item (item.key)}
    <div class="flex items-baseline justify-between gap-4">
      <dt class="text-sm text-muted-foreground">{item.label}</dt>
      <dd class="text-right text-sm tabular-nums">{item.value}</dd>
    </div>
  {/each}
</dl>
