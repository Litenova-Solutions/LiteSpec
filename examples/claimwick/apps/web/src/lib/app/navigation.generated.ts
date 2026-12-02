// Written by litespec sync from the records. Edit the records, then run litespec sync.
import type { AppNavigation } from "@litespec/ui-svelte";
export const navigation: AppNavigation = {
  groups: [
    {
      id: "expenses",
      label: "Expenses",
      items: [
        { href: "/expenses", label: "Expenses", active: false },
        { href: "/expenses/new", label: "New expense", active: false },
      ],
    },
    {
      id: "finance-audit",
      label: "Finance audit",
      items: [
        { href: "/expenses/{expenseId}/erasure", label: "Personal data erasure", active: false },
      ],
      detailLevel: "finance",
    },
  ],
  detailLevels: [
    { id: "everyday", label: "Everyday" },
    { id: "finance", label: "Finance" },
  ],
  detailLevelStorage: "person",
  density: "application-balanced",
};
