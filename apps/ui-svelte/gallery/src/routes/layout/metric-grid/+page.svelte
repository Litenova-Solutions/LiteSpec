<script lang="ts">
  // The gallery metric grid page: the Claimwick period summary with four
  // tiles in one balanced row and no trailing tile.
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
</div>
