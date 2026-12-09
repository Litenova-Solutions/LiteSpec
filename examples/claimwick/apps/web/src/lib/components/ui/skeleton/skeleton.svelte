<script lang="ts">
  import { cn } from "#lib/utils.js";

  let { class: className = "", ...rest }: { class?: string } = $props();
</script>

<div data-slot="skeleton" class={cn("animate-pulse rounded-md bg-muted", className)} {...rest}></div>
