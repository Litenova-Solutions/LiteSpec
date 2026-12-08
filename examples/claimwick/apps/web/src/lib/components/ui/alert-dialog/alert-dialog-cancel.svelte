<script lang="ts">
  import { getAlertDialogState } from "./context.js";
  import type { Snippet } from "svelte";

  let {
    disabled = false,
    child,
  }: {
    disabled?: boolean;
    child?: Snippet<[{ props: { disabled: boolean; onclick: () => void } }]>;
  } = $props();

  const dialog = getAlertDialogState();
</script>

{@render child?.({ props: { disabled, onclick: () => dialog.requestClose() } })}
