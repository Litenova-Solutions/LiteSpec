<script lang="ts">
  // The gallery property list page: the Claimwick expense record read as
  // aligned keys and values, with amounts in tabular numerals.
  import { PropertyList } from "@litespec/ui-svelte";
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Property List</h1>
  <p class="text-sm text-muted-foreground">
    The expense record e-1041 read as aligned keys and values.
  </p>
  <PropertyList
    items={[
      { key: "title", label: "Title", value: "Team lunch after the quarterly release review with the platform, finance and support teams" },
      { key: "payer", label: "Payer", value: "A. Okafor" },
      { key: "spentOn", label: "Spent on", value: "2026-11-27" },
      { key: "amount", label: "Amount", value: "$132.00" },
      { key: "state", label: "State", value: "Submitted" },
      { key: "method", label: "Method", value: "Company card" },
    ]}
  />
</div>
