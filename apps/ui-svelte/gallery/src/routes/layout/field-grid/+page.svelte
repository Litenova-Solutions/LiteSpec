<script lang="ts">
  // The gallery field grid page: the Claimwick expense entry form on the
  // aligned 12 columns, in a group of six fields and a group of two lines.
  import { FieldCell, FieldGrid } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Field Grid</h1>
  <p class="text-sm text-muted-foreground">
    The expense entry form groups payer, date, amount, state, method, and reference on the 12 columns.
  </p>
  <h2 class="text-lg font-medium">Entry fields</h2>
  <FieldGrid>
    <FieldCell span={4}>
      <p class="text-sm font-medium">Payer</p>
      <p class="text-sm">A. Okafor</p>
    </FieldCell>
    <FieldCell span={4}>
      <p class="text-sm font-medium">Spent on</p>
      <p class="text-sm tabular-nums">2026-11-27</p>
    </FieldCell>
    <FieldCell span={4}>
      <p class="text-sm font-medium">Amount</p>
      <p class="text-sm tabular-nums">$132.00</p>
    </FieldCell>
    <FieldCell span={4}>
      <p class="text-sm font-medium">State</p>
      <p class="text-sm">Submitted</p>
    </FieldCell>
    <FieldCell span={4}>
      <p class="text-sm font-medium">Method</p>
      <p class="text-sm">Company card</p>
    </FieldCell>
    <FieldCell span={4}>
      <p class="text-sm font-medium">Reference</p>
      <p class="text-sm">e-1041</p>
    </FieldCell>
  </FieldGrid>
  <h2 class="text-lg font-medium">Lines</h2>
  <FieldGrid>
    <FieldCell span={8}>
      <p class="text-sm font-medium">Title</p>
      <p class="text-sm">Team lunch after the quarterly release review with the platform, finance and support teams</p>
    </FieldCell>
    <FieldCell span={4}>
      <p class="text-sm font-medium">Line amount</p>
      <p class="text-sm tabular-nums">$132.00</p>
    </FieldCell>
  </FieldGrid>
</div>
