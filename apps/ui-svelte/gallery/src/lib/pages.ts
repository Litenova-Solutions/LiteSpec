// Every gallery page, by package folder, in the order the home page lists them.
export type GalleryPage = { href: string; label: string };
export type GalleryGroup = { title: string; pages: GalleryPage[] };

export const galleryGroups: GalleryGroup[] = [
  {
    title: "Page types",
    pages: [
      { href: "/page-types/home-page", label: "Home page" },
      { href: "/page-types/list-page", label: "List page" },
      { href: "/page-types/record-page", label: "Record page" },
      { href: "/page-types/form-page", label: "Form page" },
      { href: "/page-types/settings-page", label: "Settings page" },
      { href: "/page-types/work-page", label: "Work page" },
      { href: "/page-types/wizard-page", label: "Wizard page" },
      { href: "/page-types/report-page", label: "Report page" },
      { href: "/page-types/auth-page", label: "Auth page" },
      { href: "/page-types/outcome-page", label: "Outcome page" },
      { href: "/page-types/landing-page", label: "Landing page" },
    ],
  },
  { title: "Shell", pages: [{ href: "/shell", label: "App shell" }] },
  {
    title: "Layout",
    pages: [
      { href: "/layout/section", label: "Section" },
      { href: "/layout/field-grid", label: "Field grid" },
      { href: "/layout/property-list", label: "Property list" },
      { href: "/layout/metric-grid", label: "Metric grid" },
      { href: "/layout/action-bar", label: "Action bar" },
      { href: "/layout/action-list", label: "Action list" },
      { href: "/layout/disclosure", label: "Disclosure" },
      { href: "/layout/tabs", label: "Tabs" },
    ],
  },
  {
    title: "Data",
    pages: [
      { href: "/data", label: "Data table" },
      { href: "/data/region-state", label: "Region state" },
      { href: "/data/lines-editor", label: "Lines editor" },
      { href: "/data/selection-bar", label: "Selection bar" },
      { href: "/data/timeline", label: "Timeline" },
    ],
  },
  { title: "Fields", pages: [{ href: "/fields", label: "Fields and buttons" }] },
  {
    title: "Overlays",
    pages: [
      { href: "/overlays/dialog", label: "Dialog" },
      { href: "/overlays/side-sheet", label: "Side sheet" },
      { href: "/overlays/rule-popover", label: "Rule popover" },
      { href: "/overlays/command-palette", label: "Command palette" },
    ],
  },
  {
    title: "Feedback",
    pages: [
      { href: "/feedback/notice", label: "Notice" },
      { href: "/feedback/steps", label: "Steps" },
    ],
  },
  { title: "Values", pages: [{ href: "/values", label: "Values" }] },
  { title: "Charts", pages: [{ href: "/charts/chart-card", label: "Chart card" }] },
];
