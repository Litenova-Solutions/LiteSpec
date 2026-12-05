<script lang="ts">
  // The pagination of the LiteSpec shared UI package: the previous and next
  // addresses around the page position. The route passes the page window and
  // the address of each index; this component places no data of its own.
  import { uiLabels } from "../labels";
  import type { Href } from "../types";

  type Props = {
    index: number;
    size: number;
    total: number;
    href: (index: number) => Href;
  };

  let {
    index,
    size,
    total,
    href,
  }: Props = $props();

  const labels = uiLabels();

  const pages = $derived(Math.max(1, Math.ceil(total / Math.max(1, size))));
  const first = $derived(total === 0 ? 0 : index * size + 1);
  const last = $derived(Math.min(total, (index + 1) * size));
</script>

<!-- The footer stays flush with the table: one row, no card of its own. -->
<nav aria-label={labels.pagination} class="flex h-8 flex-wrap items-center justify-between gap-2 text-sm">
  <p class="text-sm text-muted-foreground tabular-nums">
    {labels.rangeOf(first, last, total)}
  </p>
  <div class="flex items-center gap-2">
    {#if index > 0}
      <a
        href={href(index - 1)}
        class="inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring bg-secondary text-secondary-foreground hover:bg-secondary/80"
      >
        {labels.previousPage}
      </a>
    {/if}
    <p class="text-sm text-muted-foreground tabular-nums" aria-current="page">
      {labels.pageOf(index + 1, pages)}
    </p>
    {#if index + 1 < pages}
      <a
        href={href(index + 1)}
        class="inline-flex h-8 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none focus-visible:ring-2 focus-visible:ring-ring bg-secondary text-secondary-foreground hover:bg-secondary/80"
      >
        {labels.nextPage}
      </a>
    {/if}
  </div>
</nav>
