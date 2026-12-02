<script lang="ts" generics="Row extends RowData">
  // The data table of the LiteSpec shared UI package: one table on
  // @tanstack/table-core, rendering rows, cells, and the flush footer. The
  // table orders rows through the core row model; the route passes the rows
  // and labels, and a column with as "link" opens the row.
  import { constructTable, tableFeatures, type ColumnDef, type RowData } from "@tanstack/table-core";
  import { storeReactivityBindings } from "@tanstack/table-core/store-reactivity-bindings";
  import type { Column, Href, Label } from "../types";

  type Props<Row> = {
    caption: Label;
    columns: Column<Row>[];
    rows: Row[];
    rowKey: (row: Row) => string;
    rowHref: (row: Row) => Href;
  };

  let { caption, columns, rows, rowKey, rowHref }: Props<Row> = $props();

  // The table is rebuilt whenever the rows change, so the plain store
  // bindings are enough; Svelte runes carry the reactivity.
  const features = tableFeatures({ coreReactivityFeature: storeReactivityBindings() });

  function columnAlign(column: Column<Row> | undefined): string {
    if (column?.align === "end") return "text-right";
    if (column?.as === "money" || column?.as === "date") return "text-right tabular-nums whitespace-nowrap";
    return "text-left";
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
</script>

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
          <th scope="col" class="h-8 px-2 align-middle font-medium whitespace-nowrap text-muted-foreground {columnAlign(column)}">
            {String(leaf.columnDef.header ?? "")}
          </th>
        {/each}
      </tr>
    </thead>
    <tbody>
      {#each model.rows as row (row.id)}
        <tr class="border-b transition-colors hover:bg-muted/50">
          {#each row.getAllCells() as cell (cell.id)}
            {@const column = columnFor(cell.column.id)}
            <td class="h-9 p-2 align-middle {columnAlign(column)}">
              {#if column?.cell}
                {@render column.cell(row.original)}
              {:else if column?.as === "link"}
                <a href={rowHref(row.original)} class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring">
                  {String(cell.getValue() ?? "")}
                </a>
              {:else}
                {String(cell.getValue() ?? "")}
              {/if}
            </td>
          {/each}
        </tr>
      {/each}
    </tbody>
  </table>
</div>
