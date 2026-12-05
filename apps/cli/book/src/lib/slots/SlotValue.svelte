<script lang="ts">
  import { RecordLink } from "$lib/record";
  import SlotValue from "./SlotValue.svelte";

  // One slot value: a record identifier as a link, a sentence or field name
  // as text, a list as its entries, and a map as its named values.
  type Props = { value: unknown };
  let { value }: Props = $props();
</script>

{#if typeof value === "string"}
  {#if value.includes("/")}
    <RecordLink id={value} />
  {:else}
    <span>{value}</span>
  {/if}
{:else if typeof value === "number" || typeof value === "boolean"}
  <span>{String(value)}</span>
{:else if Array.isArray(value)}
  <ul class="m-0 grid list-none gap-1 p-0">
    {#each value as entry, i (i)}
      <li><SlotValue value={entry} /></li>
    {/each}
  </ul>
{:else if typeof value === "object" && value !== null}
  <dl class="m-0 grid gap-1">
    {#each Object.entries(value) as [key, entry] (key)}
      <div class="flex flex-wrap items-baseline gap-x-2">
        <dt class="m-0 font-mono text-xs text-text-secondary">{key}</dt>
        <dd class="m-0 min-w-0 text-sm"><SlotValue value={entry} /></dd>
      </div>
    {/each}
  </dl>
{/if}
