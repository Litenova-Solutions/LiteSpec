<script lang="ts">
  // The gallery timeline page: the Timeline composite with the dated entries
  // of one Claimwick expense, from submission to reimbursement.
  import { Timeline } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Timeline</h1>
  <p class="text-sm text-muted-foreground">The dated entries of one Claimwick expense, from submission to reimbursement.</p>
  <Timeline
    title="Expense history"
    entries={[
      {
        key: "submitted",
        date: "2026-11-28",
        title: "Submitted for approval",
        description: "Rail fare to client site sent to the approver.",
      },
      {
        key: "approved",
        date: "2026-11-29",
        title: "Approved",
        description: "The approver confirmed the fare against the travel policy.",
      },
      {
        key: "reimbursed",
        date: "2026-11-30",
        title: "Reimbursed",
        description: "The amount of $84.20 returned to the expense account.",
      },
    ]}
  />
</div>
