import { getContext } from "svelte";

export const SIDEBAR_KEY = "litespec-sidebar";

export interface SidebarState {
  collapsed: boolean;
  toggle: () => void;
}

export function getSidebar(): SidebarState {
  return getContext<SidebarState>(SIDEBAR_KEY);
}
