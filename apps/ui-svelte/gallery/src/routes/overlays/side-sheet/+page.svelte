<script lang="ts">
  // The gallery side sheet page: the default sheet editing one Claimwick
  // policy facet beside the list, and the wide sheet reviewing one flagged
  // expense with the receipt beside the facts.
  import { Button, MoneyField, SideSheet, Stack } from "@litespec/ui-svelte";

  let facetOpen = $state(false);
  let reviewOpen = $state(false);
  let weekdayRate = $state("42.50");
  let weekendSupplement = $state("14.00");
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Side sheets</h1>
  <p class="text-sm text-muted-foreground">The default and wide sizes with Claimwick policy and review tasks.</p>
  <div class="flex flex-wrap gap-2">
    <Button label="Edit per-diem facet" onSelect={() => (facetOpen = true)} tone="primary" />
    <Button label="Review flagged expense" onSelect={() => (reviewOpen = true)} tone="secondary" />
  </div>
</div>

<SideSheet
  open={facetOpen}
  onOpenChange={(value) => (facetOpen = value)}
  title="Per-diem meals"
  description="The daily meals allowance the Claimwick policy pays per traveller."
  size="default"
  submit={{ label: "Save facet", onSelect: () => (facetOpen = false) }}
>
  <Stack>
    <MoneyField id="weekday-rate" label="Weekday rate" currency="$" value={weekdayRate} onInput={(value) => (weekdayRate = value)} />
    <MoneyField id="weekend-supplement" label="Weekend supplement" currency="$" value={weekendSupplement} onInput={(value) => (weekendSupplement = value)} />
  </Stack>
</SideSheet>

<SideSheet
  open={reviewOpen}
  onOpenChange={(value) => (reviewOpen = value)}
  title="Flagged expense e-1037"
  description="Coffee with the auditor, flagged for a missing receipt."
  size="wide"
  submit={{ label: "Approve expense", onSelect: () => (reviewOpen = false) }}
>
  <div class="grid gap-4 md:grid-cols-2">
    <div class="grid content-start gap-2">
      <p class="text-sm font-medium">Facts</p>
      <p class="text-sm text-muted-foreground">Submitted by Robin on 23 November 2026 for $9.80. Policy allows client meals under $25.00.</p>
    </div>
    <div class="grid content-start gap-2">
      <p class="text-sm font-medium">Receipt</p>
      <p class="text-sm text-muted-foreground">No receipt attached. The submitter added a note: card receipt faded at the till.</p>
    </div>
  </div>
</SideSheet>
