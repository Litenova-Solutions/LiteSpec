<script lang="ts">
  // The gallery feedback notices: the four notice tones with Claimwick
  // expense words, one carrying the action that fills the missing receipt.
  import { Notice } from "@litespec/ui-svelte";
</script>

<div class="mx-auto grid w-full max-w-7xl gap-4">
  <h1 class="text-2xl font-medium">Notices</h1>
  <p class="text-sm text-muted-foreground">One expense outcome or warning in the tone its severity names.</p>
  <Notice
    tone="info"
    heading="Per-diem rates follow the 2026 table"
    body="Meals in the capital reimburse at $78 a day under policy travel-04."
  />
  <Notice
    tone="success"
    heading="Expense e-1041 approved"
    body="The $132.00 team lunch moves to reimbursement on Friday."
  />
  <Notice
    tone="warning"
    heading="Receipt missing for the airport taxi"
    body="Add the $46.50 receipt before finance review on Friday."
    action={{ label: "Add receipt", href: "#add-receipt" }}
  />
  <Notice
    tone="danger"
    heading="Duplicate submission blocked"
    body="Expense e-1042 matches a rail fare already waiting for approval."
  />
</div>
