<script lang="ts">
  // The gallery command palette page: the workspace search over Claimwick
  // expense and team commands, grouped by area.
  import { Button, CommandPalette } from "@litespec/ui-svelte";

  let paletteOpen = $state(false);
  let lastChosen = $state<string | null>(null);

  function choose(label: string): void {
    lastChosen = label;
  }
</script>

<div class="grid gap-6">
  <h1 class="text-2xl font-medium">Command palette</h1>
  <p class="text-sm text-muted-foreground">One search over the workspace commands, grouped by area.</p>
  <div class="flex flex-wrap items-center gap-2">
    <Button label="Open commands" onSelect={() => (paletteOpen = true)} tone="primary" />
    {#if lastChosen !== null}
      <p class="text-sm text-muted-foreground">Last chosen: {lastChosen}</p>
    {/if}
  </div>
</div>

<CommandPalette
  open={paletteOpen}
  onOpenChange={(value) => (paletteOpen = value)}
  groups={[
    {
      heading: "Expenses",
      items: [
        { value: "new-expense", label: "New expense", href: "#new-expense" },
        { value: "review-flagged", label: "Review flagged expenses", onSelect: () => choose("Review flagged expenses") },
      ],
    },
    {
      heading: "Team",
      items: [
        { value: "invite-member", label: "Invite member", onSelect: () => choose("Invite member") },
        { value: "policy-facets", label: "Open policy facets", href: "#policy-facets" },
      ],
    },
  ]}
/>
