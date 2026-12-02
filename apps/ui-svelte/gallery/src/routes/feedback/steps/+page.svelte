<script lang="ts">
  // The gallery feedback steps: the Claimwick expense submission flow while
  // the receipt is open, and the same flow once every step is finished.
  import { Steps } from "@litespec/ui-svelte";
</script>

<div class="mx-auto grid w-full max-w-7xl gap-4">
  <h1 class="text-2xl font-medium">Steps</h1>
  <p class="text-sm text-muted-foreground">The progress of the expense submission flow, open and finished.</p>
  <Steps
    label="Expense submission"
    current="receipt"
    steps={[
      { key: "details", label: "Expense details", href: "#details" },
      { key: "receipt", label: "Receipt" },
      { key: "review", label: "Review", href: "#review" },
      { key: "submitted", label: "Submitted" },
    ]}
  />
  <Steps
    label="Finished expense submission"
    current="submitted"
    steps={[
      { key: "details", label: "Expense details", href: "#details" },
      { key: "receipt", label: "Receipt", href: "#receipt" },
      { key: "review", label: "Review", href: "#review" },
      { key: "submitted", label: "Submitted" },
    ]}
  />
</div>
