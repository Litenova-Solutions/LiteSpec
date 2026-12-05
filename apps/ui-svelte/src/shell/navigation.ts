// The navigation shape of the LiteSpec shared UI package: the groups,
// detail levels and density `litespec sync` writes to
// `src/lib/app/navigation.generated.ts` from the browser entry point. The
// app shell reads this shape; it never builds navigation of its own.
import type { Href, Label } from "../types";

export type Density = "public-light" | "application-balanced" | "admin-dense";

export type NavigationItem = {
  href: Href;
  label: Label;
  active: boolean;
  detailLevel?: string | undefined;
};

export type NavigationGroup = {
  id: string;
  label: Label;
  items: NavigationItem[];
  detailLevel?: string | undefined;
};

export type DetailLevel = {
  id: string;
  label: Label;
};

export type AppNavigation = {
  groups: NavigationGroup[];
  detailLevels?: DetailLevel[] | undefined;
  detailLevel?: string | undefined;
  detailLevelStorage?: "person" | "browser" | undefined;
  density?: Density | undefined;
};
