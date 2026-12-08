<script lang="ts">
  import type { Snippet } from "svelte";

  let {
    disabled = false,
    child,
  }: {
    disabled?: boolean;
    child?: Snippet<[{ props: { disabled: boolean } }]>;
  } = $props();
</script>

{@render child?.({ props: { disabled } })}
