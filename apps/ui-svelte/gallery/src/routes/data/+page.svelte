<script lang="ts">
  // The gallery data page: the empty state and the sortable expense table
  // with its totals row, beside the region state, lines editor, selection
  // bar, and timeline, each rendered with Claimwick expense data.
  import { DataTable, DocumentPreview, EmptyState } from "@litespec/ui-svelte";
  import type { MoneyValue, StateValue, TableSort } from "@litespec/ui-svelte";

  type ExpenseRow = {
    expense: string;
    date: string;
    amount: MoneyValue;
    state: StateValue;
  };

  const expenses: ExpenseRow[] = [
    {
      expense: "Rail fare to client site",
      date: "2026-11-28",
      amount: { amount: "84.20", currency: "USD" },
      state: { label: "Submitted", tone: "info" },
    },
    {
      expense: "Team lunch after the release review",
      date: "2026-11-27",
      amount: { amount: "132.00", currency: "USD" },
      state: { label: "Approved", tone: "positive" },
    },
    {
      expense: "Taxi from the airport",
      date: "2026-11-25",
      amount: { amount: "46.50", currency: "USD" },
      state: { label: "Flagged", tone: "caution" },
    },
  ];

  let sort = $state<TableSort | undefined>({ key: "date", direction: "ascending" });

  function cellText(row: ExpenseRow, key: string): string {
    const cell: unknown = (row as Record<string, unknown>)[key];
    if (typeof cell === "string") return cell;
    if (typeof cell === "object" && cell !== null && "amount" in cell && typeof cell.amount === "string") {
      return cell.amount;
    }
    return "";
  }

  // The table leaves the ordering to the caller, so this page reads the
  // requested sort and returns the rows ordered: amounts numerically,
  // dates and titles alphabetically.
  const ordered = $derived(
    [...expenses].sort((left, right) => {
      const direction = sort?.direction === "descending" ? -1 : 1;
      const leftText = cellText(left, sort?.key ?? "date");
      const rightText = cellText(right, sort?.key ?? "date");
      const leftNumber = Number(leftText);
      const rightNumber = Number(rightText);
      if (leftText !== "" && rightText !== "" && !Number.isNaN(leftNumber) && !Number.isNaN(rightNumber)) {
        return (leftNumber - rightNumber) * direction;
      }
      if (leftText < rightText) return -direction;
      if (leftText > rightText) return direction;
      return 0;
    }),
  );

  const totalAmount = $derived(expenses.reduce((sum, row) => sum + Number(row.amount.amount), 0).toFixed(2));
  const totals = $derived({ label: "Total", amount: { amount: totalAmount, currency: "USD" } });

  // A drawn stand-in for the receipt photo: a data URL keeps the gallery
  // self-contained while the viewer treats it like any image URL.
  const receiptSrc =
    "data:image/svg+xml;utf8," +
    "<svg xmlns='http://www.w3.org/2000/svg' width='320' height='420' viewBox='0 0 320 420'>" +
    "<rect width='320' height='420' fill='%23ffffff'/>" +
    "<rect x='24' y='24' width='180' height='20' fill='%23333333'/>" +
    "<rect x='24' y='60' width='272' height='12' fill='%23999999'/>" +
    "<rect x='24' y='82' width='240' height='12' fill='%23999999'/>" +
    "<rect x='24' y='116' width='120' height='14' fill='%23333333'/>" +
    "<rect x='24' y='142' width='272' height='10' fill='%23bbbbbb'/>" +
    "<rect x='24' y='160' width='272' height='10' fill='%23bbbbbb'/>" +
    "<rect x='24' y='178' width='200' height='10' fill='%23bbbbbb'/>" +
    "<rect x='24' y='212' width='140' height='16' fill='%23333333'/>" +
    "<rect x='24' y='240' width='272' height='12' fill='%23999999'/>" +
    "</svg>";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Data Composites</h1>
  <p class="text-sm text-muted-foreground">The shared data composites rendered with Claimwick expense data.</p>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Empty State</h2>
    <p class="text-sm text-muted-foreground">The expense list before the first receipt, with the sentence naming what to do next.</p>
    <EmptyState title="No expenses yet" body="Add a receipt to start your first report." />
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Document Preview</h2>
    <p class="text-sm text-muted-foreground">The receipt photo beside the expense facts, with zoom commands.</p>
    <DocumentPreview
      src={receiptSrc}
      mediaType="image/svg+xml"
      fileName="Receipt E-1041"
      alt="Receipt photo for the rail fare expense."
      zoomInLabel="Zoom in"
      zoomOutLabel="Zoom out"
      fitLabel="Fit"
    />
    <p class="text-sm text-muted-foreground">A type the viewer cannot draw opens through its file name.</p>
    <DocumentPreview
      src="#receipt-e-1041-raw"
      mediaType="application/zip"
      fileName="Receipt raw export"
      alt="Raw export of the receipt photo."
      zoomInLabel="Zoom in"
      zoomOutLabel="Zoom out"
      fitLabel="Fit"
    />
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Data Table</h2>
    <p class="text-sm text-muted-foreground">The Claimwick expense table sorting by date and amount, with the amount totaled.</p>
    <DataTable
      caption="Claimwick expenses"
      columns={[
        { key: "expense", label: "Expense" },
        { key: "date", label: "Date", as: "date", sortable: true },
        { key: "amount", label: "Amount", as: "money", align: "end", sortable: true },
        { key: "state", label: "State", as: "stateBadge" },
      ]}
      rows={ordered}
      rowKey={(row) => row.expense}
      {sort}
      onSort={(next) => {
        sort = next;
      }}
      {totals}
    />
  </section>
  <ul class="grid gap-2">
    <li>
      <a
        href="/data/region-state"
        class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        Region State
      </a>
    </li>
    <li>
      <a
        href="/data/lines-editor"
        class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        Lines Editor
      </a>
    </li>
    <li>
      <a
        href="/data/selection-bar"
        class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        Selection Bar
      </a>
    </li>
    <li>
      <a
        href="/data/timeline"
        class="underline underline-offset-4 outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        Timeline
      </a>
    </li>
  </ul>
</div>
