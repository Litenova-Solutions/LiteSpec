<script lang="ts">
  // The disclosure of the LiteSpec shared UI package: one labeled trigger
  // with the panel it opens, on the 150ms motion token and at once when the
  // reader prefers reduced motion. The route passes the labels and the panel.
  import { Collapsible } from "bits-ui";
  import { ChevronDown } from "@lucide/svelte";
  import type { Snippet } from "svelte";
  import type { Label } from "../types";

  type Props = {
    title: Label;
    description?: Label | undefined;
    open?: boolean | undefined;
    onOpenChange?: ((open: boolean) => void) | undefined;
    children: Snippet;
  };

  let { title, description, open = $bindable(false), onOpenChange = () => {}, children }: Props = $props();
</script>

<Collapsible.Root bind:open {onOpenChange}>
  <Collapsible.Trigger
    class="flex w-full items-center justify-between gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none transition-colors duration-150 motion-reduce:transition-none hover:bg-secondary/80 focus-visible:ring-2 focus-visible:ring-ring"
  >
    <span class="grid gap-1 text-left">
      <span>{title}</span>
      {#if description !== undefined && description !== ""}
        <span class="text-sm font-normal text-muted-foreground">{description}</span>
      {/if}
    </span>
    <ChevronDown class="size-4 shrink-0 transition-transform duration-150 motion-reduce:transition-none {open ? 'rotate-180' : ''}" />
  </Collapsible.Trigger>
  <Collapsible.Content class="grid gap-4 px-4 pt-2">
    {@render children()}
  </Collapsible.Content>
</Collapsible.Root>
