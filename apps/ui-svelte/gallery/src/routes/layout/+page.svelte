<script lang="ts">
  // The gallery layout page: the November period summary with each tile
  // naming what its figure covers, and the approvals list showing each
  // report with its submitter, total, and state.
  import { ActionList, MetricGrid } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Layout Composites</h1>
  <p class="text-sm text-muted-foreground">The shared layout composites rendered with Claimwick expense data.</p>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Metric Grid</h2>
    <p class="text-sm text-muted-foreground">The November period summary with four tiles in one row.</p>
    <MetricGrid
      items={[
        { key: "submitted", label: "Submitted", value: "$256.49", basis: "This month, 12 expenses" },
        { key: "approved", label: "Approved", value: "$631.00", basis: "This month, 9 expenses" },
        { key: "reimbursed", label: "Reimbursed", value: "$46.50", basis: "This month, 2 expenses" },
        { key: "refused", label: "Refused", value: "$9.80", basis: "This month, 1 expense" },
      ]}
    />
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Action List</h2>
    <p class="text-sm text-muted-foreground">The waiting approval reports with each submitter, total, and state.</p>
    <ActionList
      label="Expense approvals"
      items={[
        {
          key: "r-2091",
          label: "Report R-2091",
          description: "Submitted by the field team",
          value: "$256.49",
          state: { label: "Submitted", tone: "info" },
          href: "#report-r-2091",
        },
        {
          key: "r-2092",
          label: "Report R-2092",
          description: "Submitted by the support rota",
          value: "$631.00",
          state: { label: "Approved", tone: "positive" },
          href: "#report-r-2092",
        },
        {
          key: "r-2093",
          label: "Report R-2093",
          description: "Submitted by the platform team",
          value: "$46.50",
          state: { label: "Flagged", tone: "caution" },
          href: "#report-r-2093",
        },
      ]}
    />
  </section>
</div>
