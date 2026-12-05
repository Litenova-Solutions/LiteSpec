<script lang="ts">
  // The gallery feedback notices: the four notice tones with Claimwick
  // expense words, one carrying the action that fills the missing receipt.
  // The area notice below is the neutral note scoped to the bank area, and
  // the answer and insight carry their required source chips.
  import { Answer, Insight, Notice } from "@litespec/ui-svelte";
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
  <h2 class="text-lg font-medium">Area note</h2>
  <Notice
    area={{ key: "bank", slot: 1 }}
    heading="Bank card lines share one area"
    body="The three bank card lines carry the bank area mark instead of a severity tone."
  />
  <h2 class="text-lg font-medium">Answer</h2>
  <Answer
    question="Which policy covers the airport taxi receipt?"
    body="The $46.50 airport taxi receipt falls under policy travel-04 and is due before finance review on Friday."
    sources={[{ label: "Policy travel-04", href: "#policy-travel-04" }]}
    sourcesLabel="Sources"
    suggestions={[{ label: "Add receipt", href: "#add-receipt" }]}
  />
  <h2 class="text-lg font-medium">Insight</h2>
  <Insight
    label="Taxi receipts cluster on Fridays"
    body="Four of the last six taxi receipts were filed on a Friday, so the Friday review covers most of them."
    sources={[{ label: "November lines", href: "#lines-november" }]}
  />
</div>
