<script lang="ts">
  // The gallery tabs page: the Claimwick expense record with its details,
  // lines, and history behind the tab strip.
  import { PropertyList, Tabs } from "@litespec/ui-svelte";

  let tab = $state("details");

  function onValueChange(value: string): void {
    tab = value;
  }
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Tabs</h1>
  <p class="text-sm text-muted-foreground">
    Expense e-1041 with its details, lines, and history behind the tab strip.
  </p>
  <Tabs
    tabs={[
      { key: "details", label: "Details" },
      { key: "lines", label: "Lines" },
      { key: "history", label: "History" },
    ]}
    value={tab}
    {onValueChange}
  >
    {#snippet panel(key)}
      {#if key === "details"}
        <PropertyList
          items={[
            { key: "payer", label: "Payer", value: "A. Okafor" },
            { key: "spentOn", label: "Spent on", value: "2026-11-27" },
            { key: "amount", label: "Amount", value: "$132.00" },
          ]}
        />
      {:else if key === "lines"}
        <PropertyList
          items={[
            { key: "line-1", label: "Set menu for six", value: "$118.00" },
            { key: "line-2", label: "Service charge", value: "$14.00" },
          ]}
        />
      {:else}
        <PropertyList
          items={[
            { key: "submitted", label: "Submitted", value: "2026-11-27" },
            { key: "approved", label: "Approved", value: "2026-11-28" },
          ]}
        />
      {/if}
    {/snippet}
  </Tabs>
</div>
