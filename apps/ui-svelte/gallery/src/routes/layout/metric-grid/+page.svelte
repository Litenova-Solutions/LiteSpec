<script lang="ts">
  // The gallery metric grid page: the Claimwick period summary with four
  // tiles in one balanced row and no trailing tile. The three-tile grid
  // below adds the bank area mark, neutral and caution deltas, and a source
  // footer on every tile.
  import { MetricGrid } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Metric Grid</h1>
  <p class="text-sm text-muted-foreground">
    The November period summary with four tiles in one row.
  </p>
  <MetricGrid
    items={[
      { key: "submitted", label: "Submitted", value: "$256.49" },
      { key: "approved", label: "Approved", value: "$631.00" },
      { key: "reimbursed", label: "Reimbursed", value: "$46.50" },
      { key: "refused", label: "Refused", value: "$9.80" },
    ]}
  />
  <h2 class="text-lg font-medium">Three tiles with area, delta and source</h2>
  <MetricGrid
    items={[
      {
        key: "submitted",
        label: "Submitted",
        value: "$256.49",
        area: { key: "bank", slot: 1 },
        delta: { value: "+$12.40", label: "vs October", tone: "neutral" },
        source: {
          label: "November period close.",
          href: "#period-november",
          linkLabel: "View close",
        },
      },
      {
        key: "approved",
        label: "Approved",
        value: "$631.00",
        area: { key: "bank", slot: 1 },
        delta: { value: "+$48.10", label: "over target", tone: "caution" },
        source: {
          label: "Approvals through Nov 27.",
          href: "#approvals-november",
          linkLabel: "View approvals",
        },
      },
      {
        key: "refused",
        label: "Refused",
        value: "$9.80",
        area: { key: "bank", slot: 1 },
        delta: { value: "2 lines", label: "need receipts", tone: "neutral" },
        source: {
          label: "Refusals need receipts.",
          href: "#refusals",
          linkLabel: "View refusals",
        },
      },
    ]}
  />
</div>
