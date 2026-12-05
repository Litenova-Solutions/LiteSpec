<script lang="ts">
  // The tabs of the LiteSpec shared UI package: the strip of tab triggers
  // with the panel each trigger opens, on the 150ms motion token and at once
  // when the reader prefers reduced motion. The route passes one entry per
  // tab and renders each panel from its key; the strip never holds raw
  // elements.
  import { Tabs } from "bits-ui";
  import type { Snippet } from "svelte";
  import type { Label } from "../types";

  type Tab = {
    key: string;
    label: Label;
  };

  type Props = {
    tabs: Tab[];
    value: string;
    onValueChange?: ((value: string) => void) | undefined;
    panel: Snippet<[string]>;
  };

  let { tabs, value, onValueChange = () => {}, panel }: Props = $props();

  const triggerBase =
    "inline-flex h-9 items-center justify-center gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none transition-colors duration-150 motion-reduce:transition-none focus-visible:ring-2 focus-visible:ring-ring";
  const triggerActive = "bg-secondary text-secondary-foreground";
  const triggerResting = "text-muted-foreground hover:bg-secondary/80 hover:text-secondary-foreground";
</script>

<Tabs.Root {value} {onValueChange}>
  <Tabs.List class="flex flex-wrap items-center gap-2">
    {#each tabs as tab (tab.key)}
      <Tabs.Trigger value={tab.key} class="{triggerBase} {tab.key === value ? triggerActive : triggerResting}">
        {tab.label}
      </Tabs.Trigger>
    {/each}
  </Tabs.List>
  {#each tabs as tab (tab.key)}
    <Tabs.Content value={tab.key} class="grid gap-4 pt-4">
      {@render panel(tab.key)}
    </Tabs.Content>
  {/each}
</Tabs.Root>
