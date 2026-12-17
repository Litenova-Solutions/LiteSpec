// Written by litespec sync from the records. Edit the records, then run litespec sync.
export interface NavigationItem {
  href?: string;
  label: string;
  active: boolean;
  detailLevel?: string;
  icon?: string;
  defaultOpen?: boolean;
  permissions?: readonly string[];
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
      id: "health",
      label: "Health",
      items: [
        { href: "/", label: "Home", active: false },
        { href: "/check-ins", label: "Check-ins", active: false },
      ],
    },
  ],
};
