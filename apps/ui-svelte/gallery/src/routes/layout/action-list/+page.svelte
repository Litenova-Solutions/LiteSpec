<script lang="ts">
  // The gallery action list page: the Claimwick expense navigation rows with
  // the approve and refuse action rows for expense e-1041.
  import { ActionList } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Action List</h1>
  <p class="text-sm text-muted-foreground">
    The expense rows for e-1041 with its approve and refuse actions.
  </p>
  <ActionList
    label="Expense e-1041"
    items={[
      { key: "record", label: "Open expense record", href: "#expense-e-1041" },
      { key: "receipt", label: "Open receipt scan", href: "#receipt-e-1041" },
      { key: "approve", label: "Approve expense", href: "#approve-e-1041" },
      { key: "refuse", label: "Refuse expense", href: "#refuse-e-1041", tone: "danger" },
    ]}
  />
</div>
