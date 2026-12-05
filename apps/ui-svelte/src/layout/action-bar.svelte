<script lang="ts">
  // The action bar of the LiteSpec shared UI package: one row for the
  // primary, secondary, and danger actions of a page in matching sizes, with
  // 8px between controls. The route orders its actions and names one primary.
  import type { Snippet } from "svelte";

  type Props = {
    children: Snippet;
  };

  let { children }: Props = $props();
</script>

<div class="flex flex-wrap items-center gap-2">
  {@render children()}
</div>
