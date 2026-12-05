<script lang="ts">
  // The values gallery: the shared value components with Claimwick expense
  // states, amounts, dates, totals, and deltas beside longer stress content.
  // The split-decimals figures draw the fraction smaller and muted, and the
  // metric deltas show the neutral default beside the caution tone. The
  // imports read the folder source until the package entry joins it.
  import { DateTime, Figure, MetricDelta, Money, StateBadge, ValueChange } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Values</h1>
  <p class="text-sm text-muted-foreground">State badges, money amounts, dates, figures and value changes with Claimwick data.</p>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">State</h2>
    <div class="flex flex-wrap items-center gap-2">
      <StateBadge label="Draft" tone="neutral" />
      <StateBadge label="Submitted" tone="info" />
      <StateBadge label="Approved" tone="positive" />
      <StateBadge label="Flagged" tone="caution" />
      <StateBadge label="Rejected" tone="destructive" />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Money</h2>
    <div class="flex flex-wrap items-center gap-4">
      <Money amount="84.20" currency="USD" />
      <Money amount="132.00" currency="USD" />
      <Money amount="499.00" currency="USD" />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Date</h2>
    <div class="flex flex-wrap items-center gap-4">
      <DateTime value="2026-11-28" />
      <DateTime value="2026-11-24T09:30:00" withTime />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Figure</h2>
    <div class="flex flex-wrap items-center gap-4">
      <Figure value={9} />
      <Figure value={1240.5} />
      <Figure value="12 of 40 receipts" />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Figure with split decimals</h2>
    <div class="flex flex-wrap items-center gap-4">
      <Figure value={1240.5} splitDecimals={true} />
      <Figure value={132} currency="USD" splitDecimals={true} />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Metric delta</h2>
    <div class="flex flex-wrap items-center gap-4">
      <MetricDelta value="+$12.40" label="vs October" />
      <MetricDelta value="+$48.10" label="over target" tone="caution" />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Value change</h2>
    <div class="grid max-w-sm gap-4">
      <ValueChange label="Amount" before="84.20 USD" after="132.00 USD" />
      <ValueChange label="Category" before="Travel" after="Meals" />
    </div>
  </section>
  <section class="grid gap-2">
    <h2 class="text-lg font-medium">Long content</h2>
    <div class="flex flex-wrap items-center gap-2">
      <StateBadge label="A state label long enough to wrap on narrow screens" tone="info" />
      <Money amount="1234567.89" currency="USD" />
      <Figure value={1000000} />
    </div>
  </section>
</div>
