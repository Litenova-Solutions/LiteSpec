// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const entryPointFormats = {
  money: "code-and-the-currency-s-own-decimals",
  moment: "one-form-per-table-with-the-zone-stated-once",
} as const;
export const screens = {
  "screen/__SCOPE__-app.home": {
    id: "screen/__SCOPE__-app.home",
    route: "/",
    archetype: "home",
    template: "HomePage",
    href: (): string => "/",
    offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
    permissions: [] as const,
    states: [] as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
  "screen/__SCOPE__-app.check-in-list": {
    id: "screen/__SCOPE__-app.check-in-list",
    route: "/check-ins",
    archetype: "list",
    template: "ListPage",
    href: (): string => "/check-ins",
    offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
    permissions: [] as const,
    states: ["loading", "first-use", "error", "forbidden"] as const,
    columns: [
      { name: "checkInId", kind: "id" },
      { name: "recordedAt", kind: "date-time" },
      { name: "note", kind: "text" },
      { name: "state", kind: "text" },
    ] as const,
    list: {
      filters: [] as const,
      inputs: [] as const,
      identity: "checkInId",
      rowOpens: "screen/__SCOPE__-app.check-in-record",
      defaultLimit: null,
    } as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-record": (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
      "screen/__SCOPE__-app.home": (): string => "/",
    } as const,
  },
  "screen/__SCOPE__-app.check-in-record": {
    id: "screen/__SCOPE__-app.check-in-record",
    route: "/check-ins/{checkInId}",
    archetype: "detail",
    template: "DetailPage",
    href: (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
    offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
    permissions: [] as const,
    states: ["loading", "not-found", "error", "forbidden"] as const,
    detail: {
      read: "use-case/health.read-check-in",
      identity: "checkInId",
      facts: [
        { name: "checkInId", kind: "id" },
        { name: "recordedAt", kind: "date-time" },
        { name: "note", kind: "text" },
        { name: "state", kind: "text" },
      ] as const,
    } as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
export type TemplateValue = string | boolean | { amount: string; currency: string } | null;
export type RowFor<C extends { columns: readonly { name: string }[] }> =
  Record<C["columns"][number]["name"], TemplateValue>;
export type FilterFor<C extends { list: { filters: readonly { name: string }[] } }> =
  C["list"]["filters"][number]["name"];
export type CheckInListRow = RowFor<(typeof screens)["screen/__SCOPE__-app.check-in-list"]>;
export type CheckInListFilter = FilterFor<(typeof screens)["screen/__SCOPE__-app.check-in-list"]>;
export type CheckInRecordDetail = Record<(typeof screens)["screen/__SCOPE__-app.check-in-record"]["detail"]["facts"][number]["name"], TemplateValue>;
