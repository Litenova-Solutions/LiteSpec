<script lang="ts">
  // The gallery shell page: the AppShell frame with Claimwick navigation,
  // a workspace switcher, a command host, and the expense list in the main
  // region. The shell slice owns this address; the shared gallery layout
  // above it is owned elsewhere.
  import { ActionList, AppShell, Button, CommandPalette } from "@litespec/ui-svelte";
  import type { AppNavigation } from "@litespec/ui-svelte";

  let detailLevel = $state("everyday");
  let paletteOpen = $state(false);

  const navigation: AppNavigation = $derived({
    groups: [
      {
        id: "daily",
        label: "Daily work",
        items: [
          { href: "#expenses", label: "Expenses", active: true },
          { href: "#expenses-new", label: "New expense", active: false },
          { href: "#approvals", label: "Approvals", active: false },
        ],
      },
      {
        id: "periodic",
        label: "Periodic work",
        items: [{ href: "#payouts", label: "Payouts", active: false }],
      },
      {
        id: "settings",
        label: "Settings",
        items: [{ href: "#settings-policies", label: "Policies", active: false }],
      },
      {
        id: "posting",
        label: "Posting",
        detailLevel: "finance",
        items: [
          { href: "#posting-detail", label: "Posting detail", active: false },
          { href: "#ledger", label: "Ledger", active: false },
        ],
      },
    ],
    detailLevels: [
      { id: "everyday", label: "Everyday" },
      { id: "finance", label: "Finance" },
    ],
    detailLevel,
    detailLevelStorage: "person",
    density: "application-balanced",
  });
</script>

<AppShell
  appName="Claimwick"
  homeHref="#expenses"
  {navigation}
  routeKey="#expenses"
  skipLink="Skip to content"
  navigationLabel="Primary"
  menuLabel="Menu"
  detailLevelLabel="Detail level"
  onDetailLevel={(id) => (detailLevel = id)}
  paletteTrigger={{ label: "Search commands", onSelect: () => (paletteOpen = true) }}
>
  {#snippet workspace()}
    <Button label="Claimwick Ltd" href="#workspace" tone="secondary" />
  {/snippet}
  {#snippet palette()}
    <CommandPalette
      open={paletteOpen}
      onOpenChange={(value) => (paletteOpen = value)}
      groups={[
        {
          heading: "Expenses",
          items: [
            { value: "new-expense", label: "New expense", href: "#expenses-new" },
            { value: "approvals", label: "Approvals", href: "#approvals" },
          ],
        },
      ]}
    />
  {/snippet}
  <h1 class="text-2xl font-medium">Expenses</h1>
  <p class="text-sm text-muted-foreground">
    Expenses submitted for approval and reimbursement at Claimwick Ltd.
  </p>
  <ActionList
    label="Expenses"
    items={[
      { key: "e-1042", label: "Rail fare to client site", href: "#expense-e-1042" },
      { key: "e-1041", label: "Team lunch after the quarterly release review", href: "#expense-e-1041" },
      { key: "e-1040", label: "Printer paper for the office", href: "#expense-e-1040" },
    ]}
  />
</AppShell>
