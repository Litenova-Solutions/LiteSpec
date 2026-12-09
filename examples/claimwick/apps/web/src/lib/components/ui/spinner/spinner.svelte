<script lang="ts">
  import { cn } from "#lib/utils.js";
  import LoaderIcon from "@lucide/svelte/icons/loader-circle";
  import type { ComponentProps } from "svelte";

  let { class: className = "", ...restProps }: { class?: string } & ComponentProps<typeof LoaderIcon> = $props();
</script>

<LoaderIcon role="status" aria-label="Loading" class={cn("size-4 animate-spin", className)} {...restProps} />
