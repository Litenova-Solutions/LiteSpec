<script lang="ts">
  // The field grid of the LiteSpec shared UI package: the aligned 12
  // columns form fields sit on, in groups of at most 6 fields. Each field
  // the route places names the columns it spans with a field cell.
  import type { Snippet } from "svelte";

  type Props = {
    children: Snippet;
  };

  let { children }: Props = $props();
</script>

<div class="grid grid-cols-12 gap-4">
  {@render children()}
</div>
