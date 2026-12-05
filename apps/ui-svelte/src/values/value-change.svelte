<script lang="ts">
  // The value change of the LiteSpec shared UI package: the one way a page
  // shows a value an event replaced, the old value struck in the
  // destructive tone above the new value in the positive tone. The del and
  // ins elements let assistive technology hear a removal and an addition.
  import type { Label } from "../types";

  type Props = {
    label: Label;
    before: string;
    after: string;
  };

  let { label, before, after }: Props = $props();
</script>

<div role="group" aria-label={label} class="grid gap-1 text-sm">
  <del class="block rounded-md border-l-2 border-destructive bg-destructive/10 px-2 py-1 text-destructive">{before}</del>
  <ins class="block rounded-md border-l-2 border-green-700 bg-green-100 px-2 py-1 text-green-900 no-underline dark:border-green-400 dark:bg-green-950 dark:text-green-100">{after}</ins>
</div>
