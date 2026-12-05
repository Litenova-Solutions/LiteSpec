<script lang="ts">
  // The gallery settings page: the SettingsPage page type with the Claimwick
  // workspace areas, the general facet with its workspace fields, the
  // approval threshold table with row links, and the notification level
  // table with plain rows.
  import { SettingsPage, columnsGroup } from "@litespec/ui-svelte";
  import type { Column, MoneyValue } from "@litespec/ui-svelte";

  type Threshold = {
    level: string;
    limit: MoneyValue;
    updated: string;
  };

  const thresholds: Threshold[] = [
    { level: "Team lead", limit: { amount: "100.00", currency: "USD" }, updated: "2026-11-01" },
    { level: "Finance manager", limit: { amount: "1000.00", currency: "USD" }, updated: "2026-11-01" },
    { level: "Director", limit: { amount: "10000.00", currency: "USD" }, updated: "2026-10-15" },
  ];

  const columns: Column<Threshold>[] = [
    { key: "level", label: "Level", as: "text" },
    { key: "limit", label: "Limit", as: "money" },
    { key: "updated", label: "Updated", as: "date" },
  ];
</script>

<SettingsPage
  title="Settings"
  description="How the Claimwick workspace behaves."
  facet="General"
  facetsLabel="Settings areas"
  facets={[
    { key: "general", label: "General", href: "#general", active: true },
    { key: "approvals", label: "Approvals", href: "#approvals", active: false },
    { key: "notifications", label: "Notifications", href: "#notifications", active: false },
  ]}
  groups={[
    {
      kind: "fields",
      key: "workspace",
      title: "Workspace",
      description: "The name, plan, and budget of the Claimwick workspace.",
      fields: [
        {
          title: "Identity",
          fields: [
            { key: "name", label: "Name", value: "Claimwick demo workspace" },
            { key: "created", label: "Created", value: "2026-01-15", as: "date" },
            { key: "state", label: "State", value: { label: "Active", tone: "positive" }, as: "stateBadge" },
          ],
        },
        {
          title: "Billing",
          fields: [
            { key: "plan", label: "Plan", value: "Business" },
            { key: "budget", label: "Monthly budget", value: { amount: "5000.00", currency: "USD" }, as: "money" },
            { key: "portal", label: "Billing portal", value: "#billing-portal", as: "link" },
          ],
        },
      ],
      command: { label: "Save changes", href: "#save-workspace" },
      state: "ready",
      errorText: "The workspace settings failed to load.",
    },
    columnsGroup({
      kind: "columns",
      key: "thresholds",
      title: "Approval thresholds",
      description: "The amount each approver level may approve.",
      columns,
      rows: thresholds,
      rowKey: (row: Threshold) => row.level,
      rowHref: (row: Threshold) => `#threshold-${row.level.toLowerCase().replace(" ", "-")}`,
      state: "ready",
      errorText: "The approval thresholds failed to load.",
    }),
    columnsGroup({
      kind: "columns",
      key: "levels",
      title: "Notification levels",
      description: "The amount each notification level watches.",
      columns,
      rows: thresholds,
      rowKey: (row: Threshold) => row.level,
      state: "ready",
      errorText: "The notification levels failed to load.",
    }),
  ]}
/>
