// Written by litespec sync from the records. Edit the records, then run litespec sync.
import type { AppNavigation } from "@litespec/ui-svelte";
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
  density: "application-balanced",
};
