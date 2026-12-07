<script lang="ts">
  // The filter bar of the LiteSpec shared UI package: one search, select,
  // date or date range control per filter, in filter order. Each option and
  // label arrives translated from the route; an option with an empty value
  // clears its filter, and a date range sets its from and to keys apart.
  import type { Filter } from "../types";
  import { uiLabels } from "../labels";

  type Props = {
    id?: string | undefined;
    filters: Filter[];
    values: Record<string, string | null>;
    onFilter: (key: string, value: string | null) => void;
  };

  let { id, filters, values, onFilter }: Props = $props();

  const labels = uiLabels();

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
    {:else if filter.kind === "checkbox"}
      <label class="inline-flex h-9 items-center gap-2 rounded-md border border-input bg-background px-3 text-sm font-medium outline-none focus-within:ring-2 focus-within:ring-ring">
        <input
          type="checkbox"
          class="h-4 w-4 accent-primary"
          checked={valueFor(filter.key) === "true"}
          onchange={(event) => onFilter(filter.key, event.currentTarget.checked ? "true" : null)}
        />
        <span>{filter.label}</span>
      </label>
    {:else}
      <label class="grid gap-1 text-sm">
        <span class="font-medium">{filter.label}</span>
        {#if filter.kind === "select"}
          <select
            class="h-9 min-w-36 rounded-md border border-input bg-background px-3 py-2 text-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
            value={valueFor(filter.key)}
            onchange={(event) => select(filter.key, event.currentTarget.value)}
          >
            {#if !filter.options.some((option) => option.value === "")}
              <option value="">{labels.all}</option>
            {/if}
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
