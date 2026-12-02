<script lang="ts">
  // The gallery chart card page: the ChartCard with Claimwick monthly spending
  // by expense category, five series each in its own color, and the table
  // view for the same figures.
  import { ChartCard, Stack } from "@litespec/ui-svelte";

  const categories = ["Sep 2026", "Oct 2026", "Nov 2026", "Dec 2026"];

  const series = [
    { key: "travel", label: "Travel", values: [130.7, 210.4, 96.2, 184.9] },
    { key: "meals", label: "Meals", values: [141.8, 132.0, 168.5, 122.3] },
    { key: "lodging", label: "Lodging", values: [0, 320.0, 275.5, 0] },
    { key: "office", label: "Office supplies", values: [24.99, 61.4, 18.2, 42.75] },
    { key: "client", label: "Client entertaining", values: [88.0, 0, 112.6, 64.2] },
  ];

  function formatValue(value: number): string {
    return `$${value.toFixed(2)}`;
  }
</script>

<Stack gap="lg">
  <h1 class="text-2xl font-medium">Chart Card</h1>
  <ChartCard
    title="Spending by category"
    description="Monthly spending across expense categories, each in its own color."
    {categories}
    {series}
    {formatValue}
    state="ready"
    empty="No spending figures match these filters."
    errorText="The spending figures failed to load."
  />
</Stack>
