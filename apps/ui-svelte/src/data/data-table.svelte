<script lang="ts" generics="Row extends RowData">
  // The data table of the LiteSpec shared UI package: one table on
  // @tanstack/table-core, rendering rows, cells, the totals row, and the
  // flush footer. A sortable column draws its header as a button reporting
  // the requested sort; the caller reads the rows and returns them ordered.
  // The route passes the rows and labels, a column with as "link" opens the
  // row, and a money, date or state column draws its value through Money,
  // DateTime or StateBadge. A table with a row address and no row actions
  // shows a trailing chevron; a table with row actions shows a trailing menu
  // button whose floating menu closes on Escape, outside press, or scroll.
  import { ArrowDown, ArrowUp, ChevronRight, Ellipsis } from "@lucide/svelte";
  import { constructTable, tableFeatures, type ColumnDef, type RowData } from "@tanstack/table-core";
  import { storeReactivityBindings } from "@tanstack/table-core/store-reactivity-bindings";
  import type { Column, Href, Label, MoneyValue, RowAction, TableSort } from "../types";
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
    rowActions?: ((row: Row) => RowAction[]) | undefined;
    rowActionsLabel?: Label | undefined;
  };

  let {
    caption,
    columns,
    rows,
    rowKey,
    rowHref,
    sort,
    onSort,
    totals,
    rowActions,
    rowActionsLabel = "Row actions",
  }: Props<Row> = $props();

  // The table is rebuilt whenever the rows change, so the plain store
  // bindings are enough; Svelte runes carry the reactivity.
  const features = tableFeatures({ coreReactivityFeature: storeReactivityBindings() });

  // The open row menu: the row id it belongs to, its floating position, and
  // the actions of that row. Only one menu opens at a time.
  let openMenuId: string | null = $state(null);
  let menuTop = $state(0);
  let menuLeft = $state(0);
  let menuItems: RowAction[] = $state([]);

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

  // A table with a row address and no row actions draws one trailing
  // chevron; a table with row actions draws one trailing menu instead.
  const hasActions = $derived(rowActions !== undefined);
  const hasTrailingChevron = $derived(rowHref !== undefined && rowActions === undefined);

  // The menu floats fixed beside its button so an overflow-hidden card never
  // clips it; it stays shut when the row offers no actions.
  function toggleMenu(id: string, row: Row, invoker: HTMLElement): void {
    if (openMenuId === id) {
      openMenuId = null;
      return;
    }
    const items = rowActions?.(row) ?? [];
    if (items.length === 0) {
      openMenuId = null;
      return;
    }
    const rect = invoker.getBoundingClientRect();
    menuTop = rect.bottom + 4;
    menuLeft = Math.max(8, rect.right - 192);
    menuItems = items;
    openMenuId = id;
  }

  function closeMenu(): void {
    openMenuId = null;
  }

  function onWindowPointerDown(event: MouseEvent): void {
    if (openMenuId === null) return;
    const target = event.target as HTMLElement | null;
    if (target?.closest("[data-row-menu]") != null) return;
    closeMenu();
  }

  function onWindowKeyDown(event: KeyboardEvent): void {
    if (event.key === "Escape") closeMenu();
  }

  // A table with a row address opens each row from one cell: the column
  // marked as a link, or the first column when none is, so every row a
  // reader can open shows a link whatever its columns hold.
  const linkColumn = $derived(
    rowHref === undefined ? undefined : (columns.find((column) => column.as === "link") ?? columns[0])?.key,
  );
</script>

<svelte:window onclick={onWindowPointerDown} onkeydown={onWindowKeyDown} onscroll={closeMenu} />

{#snippet value(column: Column<Row> | undefined, cellValue: unknown)}
  {#if column?.as === "money" && moneyOf(cellValue) !== null}
    {@const money = moneyOf(cellValue)}
    {#if money !== null}
      {#if Number(money.amount) === 0}
        <span class="text-muted-foreground"><Money amount={money.amount} currency={money.currency} /></span>
      {:else}
        <Money amount={money.amount} currency={money.currency} />
      {/if}
    {/if}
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
  onscroll={closeMenu}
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
        {#if hasActions}
          <th scope="col" class="h-8 w-10 px-2 align-middle"><span class="sr-only">{rowActionsLabel}</span></th>
        {:else if hasTrailingChevron}
          <th scope="col" aria-hidden="true" class="h-8 w-10 px-2 align-middle"></th>
        {/if}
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
          {#if hasActions}
            <td class="h-9 w-10 p-2 text-right align-middle">
              <button
                type="button"
                data-row-menu
                aria-haspopup="menu"
                aria-expanded={openMenuId === row.id}
                aria-label={rowActionsLabel}
                onclick={(event) => {
                  event.stopPropagation();
                  toggleMenu(row.id, row.original, event.currentTarget);
                }}
                class="inline-flex h-8 w-8 items-center justify-center rounded-md text-muted-foreground outline-none transition-colors hover:bg-muted hover:text-foreground focus-visible:ring-2 focus-visible:ring-ring"
              >
                <Ellipsis size={16} aria-hidden="true" />
              </button>
            </td>
          {:else if hasTrailingChevron}
            <td class="h-9 w-10 p-2 align-middle">
              <ChevronRight size={16} aria-hidden="true" class="text-muted-foreground" />
            </td>
          {/if}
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
          {#if hasActions || hasTrailingChevron}
            <td></td>
          {/if}
        </tr>
      </tfoot>
    {/if}
  </table>
</div>

{#if openMenuId !== null}
  <div
    data-row-menu
    role="menu"
    aria-label={rowActionsLabel}
    class="fixed z-50 min-w-48 rounded-md border border-border bg-card p-1 shadow-md"
    style="top: {menuTop}px; left: {menuLeft}px;"
  >
    {#each menuItems as item, index (index)}
      {#if item.href !== undefined}
        <a
          href={item.href}
          role="menuitem"
          onclick={() => {
            item.onSelect?.();
            closeMenu();
          }}
          class="flex w-full items-center rounded-sm px-2 py-1.5 text-sm outline-none hover:bg-muted focus-visible:ring-2 focus-visible:ring-ring {item.tone === 'danger' ? 'text-destructive' : ''}"
        >
          {item.label}
        </a>
      {:else}
        <button
          type="button"
          role="menuitem"
          onclick={() => {
            item.onSelect?.();
            closeMenu();
          }}
          class="flex w-full items-center rounded-sm px-2 py-1.5 text-sm outline-none hover:bg-muted focus-visible:ring-2 focus-visible:ring-ring {item.tone === 'danger' ? 'text-destructive' : ''}"
        >
          {item.label}
        </button>
      {/if}
    {/each}
  </div>
{/if}
