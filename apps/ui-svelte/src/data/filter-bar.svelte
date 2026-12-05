<script lang="ts">
  // The filter bar of the LiteSpec shared UI package: one search, select,
  // date or date range control per filter, in filter order. Each option and
  // label arrives translated from the route; an option with an empty value
  // clears its filter, and a date range sets its from and to keys apart.
  import type { Filter } from "../types";

  type Props = {
    id?: string | undefined;
    filters: Filter[];
    values: Record<string, string | null>;
    onFilter: (key: string, value: string | null) => void;
  };

  let { id, filters, values, onFilter }: Props = $props();

  function valueFor(key: string): string {
    return values[key] ?? "";
  }

  function select(key: string, value: string): void {
    onFilter(key, value === "" ? null : value);
  }
</script>

<div {id} class="flex flex-wrap items-end gap-2" role="search">
  {#each filters as filter (filter.key)}
    {#if filter.kind === "dateRange"}
      <div class="flex items-end gap-2">
        <label class="grid gap-1 text-sm">
          <span class="font-medium">{filter.label}</span>
          <input
            type="date"
            class="h-9 rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring tabular-nums"
            value={valueFor(filter.key)}
            oninput={(event) => select(filter.key, event.currentTarget.value)}
          />
        </label>
        <label class="grid gap-1 text-sm">
          <span class="font-medium">{filter.toLabel}</span>
          <input
            type="date"
            class="h-9 rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring tabular-nums"
            value={valueFor(filter.toKey)}
            min={valueFor(filter.key) === "" ? undefined : valueFor(filter.key)}
            oninput={(event) => select(filter.toKey, event.currentTarget.value)}
          />
        </label>
      </div>
    {:else}
      <label class="grid gap-1 text-sm">
        <span class="font-medium">{filter.label}</span>
        {#if filter.kind === "select"}
          <select
            class="h-9 rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
            value={valueFor(filter.key)}
            onchange={(event) => select(filter.key, event.currentTarget.value)}
          >
            {#each filter.options as option (option.value)}
              <option value={option.value}>{option.label}</option>
            {/each}
          </select>
        {:else if filter.kind === "date"}
          <input
            type="date"
            class="h-9 rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring tabular-nums"
            value={valueFor(filter.key)}
            oninput={(event) => select(filter.key, event.currentTarget.value)}
          />
        {:else}
          <input
            type="search"
            class="h-9 rounded-md border border-input bg-background px-4 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
            value={valueFor(filter.key)}
            oninput={(event) => select(filter.key, event.currentTarget.value)}
          />
        {/if}
      </label>
    {/if}
  {/each}
</div>
