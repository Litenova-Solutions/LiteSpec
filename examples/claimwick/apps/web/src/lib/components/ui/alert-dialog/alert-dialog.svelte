<script lang="ts">
  import { setAlertDialogState } from "./context.js";
  import type { Snippet } from "svelte";

  let { open = $bindable(false), children }: { open?: boolean; children?: Snippet } = $props();

  setAlertDialogState({
    get open() {
      return open;
    },
    requestClose: () => {
      open = false;
    },
  });
</script>

{@render children?.()}
