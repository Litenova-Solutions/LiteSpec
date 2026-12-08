<script lang="ts">
  import { cn } from "#lib/utils.js";
  import type { Snippet } from "svelte";

  let { class: className = "", children, ...rest }: { class?: string; children?: Snippet } = $props();
</script>

<details data-slot="dropdown-menu" class={cn("relative inline-block", className)} {...rest}>
  {@render children?.()}
</details>
