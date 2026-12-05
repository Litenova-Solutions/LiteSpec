<script lang="ts">
  // The action list of the LiteSpec shared UI package: one column of
  // navigation and action rows with matching 36px heights and 8px between
  // rows. A navigation row carries an address; an action row carries a
  // selection. The route passes the labels; this component adds no words.
  import type { Href, Label, StateValue } from "../types";
  import StateBadge from "../values/state-badge.svelte";

  type Item = {
    key: string;
    label: Label;
    description?: Label | undefined;
    value?: Label | undefined;
    state?: StateValue | undefined;
    href?: Href | undefined;
    onSelect?: (() => void) | undefined;
    tone?: "primary" | "secondary" | "danger" | undefined;
    disabled?: boolean | undefined;
  };

  type Props = {
    label: Label;
    items: Item[];
  };

  let { label, items }: Props = $props();

  const rowBase =
    "flex min-h-9 w-full items-center justify-between gap-2 rounded-md px-4 py-2 text-sm font-medium outline-none transition-colors duration-150 motion-reduce:transition-none focus-visible:ring-2 focus-visible:ring-ring";
  const rowResting = "hover:bg-secondary/80";
  const rowDanger = "text-destructive hover:bg-destructive/10";
</script>

{#snippet rowContent(item: Item)}
  <span class="min-w-0 text-left">
    <span class="block">{item.label}</span>
    {#if item.description !== undefined}
      <span class="block text-xs font-normal text-muted-foreground">{item.description}</span>
    {/if}
  </span>
  {#if item.value !== undefined || item.state !== undefined}
    <span class="flex shrink-0 items-center gap-2">
      {#if item.value !== undefined}
        <span class="text-sm font-normal tabular-nums text-muted-foreground">{item.value}</span>
      {/if}
      {#if item.state !== undefined}
        <StateBadge label={item.state.label} tone={item.state.tone} />
      {/if}
    </span>
  {/if}
{/snippet}

<nav aria-label={label}>
  <ul class="grid gap-1">
    {#each items as item (item.key)}
      <li>
        {#if item.href !== undefined && !(item.disabled ?? false)}
          <a href={item.href} onclick={item.onSelect} class="{rowBase} {item.tone === 'danger' ? rowDanger : rowResting}">
            {@render rowContent(item)}
          </a>
        {:else}
          <button type="button" disabled={item.disabled ?? false} onclick={item.onSelect} class="{rowBase} {item.tone === 'danger' ? rowDanger : rowResting} disabled:pointer-events-none disabled:opacity-50">
            {@render rowContent(item)}
          </button>
        {/if}
      </li>
    {/each}
  </ul>
</nav>
