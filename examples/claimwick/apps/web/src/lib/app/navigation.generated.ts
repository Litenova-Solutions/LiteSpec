// Written by litespec sync from the records. Edit the records, then run litespec sync.
export interface NavigationItem {
  href?: string;
  label: string;
  active: boolean;
  detailLevel?: string;
  icon?: string;
  defaultOpen?: boolean;
  children?: NavigationItem[];
}
export interface NavigationGroup {
  id: string;
  label: string;
  items: NavigationItem[];
  detailLevel?: string;
}
export interface NavigationDetailLevel {
  id: string;
  label: string;
}
export interface AppNavigation {
  groups: NavigationGroup[];
  detailLevels?: NavigationDetailLevel[];
  detailLevelStorage?: string;
}
export const navigation: AppNavigation = {
  groups: [
    {
      id: "expenses",
      label: "Expenses",
      items: [
        { href: "/", label: "Home", active: false },
        { href: "/expenses", label: "Expenses", active: false },
        { href: "/expenses/new", label: "New expense", active: false },
      ],
    },
    {
      id: "settings",
      label: "Settings",
      items: [
        { href: "/settings", label: "Settings", active: false },
      ],
    },
    {
      id: "finance-audit",
      label: "Finance audit",
      items: [
        { href: "/reports", label: "Reimbursements", active: false },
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
};
