<script lang="ts" generics="Row extends RowData">
  // The data table of the LiteSpec shared UI package: one table on
  // @tanstack/table-core, rendering rows, cells, the totals row, and the
  // flush footer. A sortable column draws its header as a button reporting
  // the requested sort; the caller reads the rows and returns them ordered.
  // The route passes the rows and labels, a column with as "link" opens the
  // row, and a money, date or state column draws its value through Money,
  // DateTime or StateBadge.
  import { ArrowDown, ArrowUp } from "@lucide/svelte";
  import { constructTable, tableFeatures, type ColumnDef, type RowData } from "@tanstack/table-core";
  import { storeReactivityBindings } from "@tanstack/table-core/store-reactivity-bindings";
  import type { Column, Href, Label, MoneyValue, TableSort } from "../types";
  import { stateValueOf } from "../values/state-value";
  import DateTime from "../values/date-time.svelte";
  import Money from "../values/money.svelte";
  import StateBadge from "../values/state-badge.svelte";

  type Totals<Row> = { label: Label } & Partial<Record<keyof Row & string, unknown>>;

  type Props<Row> = {
    caption: Label;
    columns: Column<Row>[];
    rows: Row[];
    rowKey: (row: Row) => string;
    rowHref?: ((row: Row) => Href) | undefined;
    sort?: TableSort | undefined;
    onSort?: ((sort: TableSort) => void) | undefined;
    totals?: Totals<Row> | undefined;
  };

  let { caption, columns, rows, rowKey, rowHref, sort, onSort, totals }: Props<Row> = $props();

  // The table is rebuilt whenever the rows change, so the plain store
  // bindings are enough; Svelte runes carry the reactivity.
  const features = tableFeatures({ coreReactivityFeature: storeReactivityBindings() });

  // A link column keeps a readable width on a narrow screen; the table
  // region scrolls instead of wrapping the title word by word.
  function cellClass(column: Column<Row> | undefined): string {
    if (column?.as === "link") return "min-w-40 text-left";
    if (column?.align === "end") return "text-right";
    if (column?.as === "money" || column?.as === "date") return "text-right tabular-nums whitespace-nowrap";
    return "text-left";
  }

  // The column types hold a money, date or state value to its kind; these
  // guards keep a row that breaks the type drawing as plain text.
  function moneyOf(value: unknown): MoneyValue | null {
    if (typeof value !== "object" || value === null) return null;
    if (!("amount" in value) || !("currency" in value)) return null;
    const { amount, currency } = value;
    return typeof amount === "string" && typeof currency === "string" ? { amount, currency } : null;
  }


  function textOf(value: unknown): string {
    if (typeof value === "string") return value;
    if (typeof value === "number" || typeof value === "boolean") return String(value);
    return "";
  }

  const defs = $derived<ColumnDef<typeof features, Row>[]>(
    columns.map((column) => ({
      id: column.key,
      header: column.label,
      accessorFn: (row: Row) => row[column.key],
    })),
  );

  const table = $derived(
    constructTable({
      features,
      columns: defs,
      data: rows,
      getRowId: (row: Row) => rowKey(row),
    }),
  );

  const model = $derived(table.getRowModel());

  function columnFor(id: string): Column<Row> | undefined {
    return columns.find((column) => column.key === id);
  }

  // Sorting stays with the caller, who reads the rows: the header button
  // only reports which column the reader chose and in which direction.
  // Choosing the sorted column again turns the direction around.
  function requestSort(key: string): void {
    if (sort?.key === key) {
      onSort?.({ key, direction: sort.direction === "ascending" ? "descending" : "ascending" });
    } else {
      onSort?.({ key, direction: "ascending" });
    }
  }

  function sortValue(key: string): "ascending" | "descending" | "none" | undefined {
    const column = columnFor(key);
    if (column?.sortable !== true) return undefined;
    return sort?.key === key ? sort.direction : "none";
  }

  function totalsLabel(): Label {
    return totals?.label ?? "";
  }

  function totalOf(id: string): unknown {
    if (totals === undefined) return undefined;
    return (totals as Record<string, unknown>)[id];
  }

  // A table with a row address opens each row from one cell: the column
  // marked as a link, or the first column when none is, so every row a
  // reader can open shows a link whatever its columns hold.
  const linkColumn = $derived(
    rowHref === undefined ? undefined : (columns.find((column) => column.as === "link") ?? columns[0])?.key,
  );
</script>

{#snippet value(column: Column<Row> | undefined, cellValue: unknown)}
  {#if column?.as === "money" && moneyOf(cellValue) !== null}
    {@const money = moneyOf(cellValue)}
    {#if money !== null}<Money amount={money.amount} currency={money.currency} />{/if}
  {:else if column?.as === "date" && typeof cellValue === "string"}
    <DateTime value={cellValue} />
  {:else if column?.as === "stateBadge" && stateValueOf(cellValue) !== null}
    {@const badge = stateValueOf(cellValue)}
    {#if badge !== null}<StateBadge label={badge.label} tone={badge.tone} />{/if}
  {:else}
    {textOf(cellValue)}
  {/if}
{/snippet}

<!-- A narrow screen scrolls the table inside its own region, never the page. -->
<div
  class="relative w-full overflow-x-auto outline-none focus-visible:ring-2 focus-visible:ring-ring"
  role="region"
  aria-label={caption}
>
  <table class="w-full caption-bottom text-sm">
    <caption class="sr-only">{caption}</caption>
    <thead>
      <tr class="border-b">
        {#each table.getAllLeafColumns() as leaf (leaf.id)}
          {@const column = columnFor(leaf.id)}
          <th scope="col" aria-sort={sortValue(leaf.id)} class="h-8 px-2 align-middle font-medium whitespace-nowrap text-muted-foreground {cellClass(column)}">
            {#if column?.sortable === true}
              {@const active = sort?.key === column.key}
              <button
                type="button"
                onclick={() => requestSort(column.key)}
                class="inline-flex items-center gap-1 rounded-sm outline-none focus-visible:ring-2 focus-visible:ring-ring"
              >
                <span>{String(leaf.columnDef.header ?? "")}</span>
                {#if active}
                  {#if sort?.direction === "ascending"}
                    <ArrowUp size={16} aria-hidden="true" />
                  {:else}
                    <ArrowDown size={16} aria-hidden="true" />
                  {/if}
                {/if}
              </button>
            {:else}
              {String(leaf.columnDef.header ?? "")}
            {/if}
          </th>
        {/each}
      </tr>
    </thead>
    <tbody>
      {#each model.rows as row (row.id)}
        <tr class="border-b transition-colors hover:bg-muted/50">
          {#each row.getAllCells() as cell (cell.id)}
            {@const column = columnFor(cell.column.id)}
            <td class="h-9 p-2 align-middle {cellClass(column)}">
              {#if column?.cell}
                {@render column.cell(row.original)}
              {:else if rowHref !== undefined && cell.column.id === linkColumn}
                <a href={rowHref(row.original)} class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring">
                  {@render value(column, cell.getValue())}
                </a>
              {:else}
                {@render value(column, cell.getValue())}
              {/if}
            </td>
          {/each}
        </tr>
      {/each}
    </tbody>
    {#if totals !== undefined}
      <tfoot>
        <tr class="border-t font-medium">
          {#each table.getAllLeafColumns() as leaf, index (leaf.id)}
            {@const column = columnFor(leaf.id)}
            <td class="h-9 p-2 align-middle {cellClass(column)}">
              {#if index === 0}
                {totalsLabel()}
              {:else}
                {@render value(column, totalOf(leaf.id))}
              {/if}
            </td>
          {/each}
        </tr>
      </tfoot>
    {/if}
  </table>
</div>
