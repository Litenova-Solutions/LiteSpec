// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const entryPointFormats = {
  money: "code-and-the-currency-s-own-decimals",
  moment: "one-form-per-table-with-the-zone-stated-once",
} as const;
export const screens = {
  "screen/team-expenses-app.home": {
    id: "screen/team-expenses-app.home",
    route: "/",
    archetype: "home",
    template: "HomePage",
    href: (): string => "/",
    offers: ["use-case/health.list-check-ins"] as const,
    permissions: [] as const,
    states: [] as const,
    leadsTo: {
      "screen/team-expenses-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
  "screen/team-expenses-app.check-in-list": {
    id: "screen/team-expenses-app.check-in-list",
    route: "/check-ins",
    archetype: "list",
    template: "ListPage",
    href: (): string => "/check-ins",
    offers: ["use-case/health.list-check-ins"] as const,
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
      identity: "checkInId",
      rowOpens: "screen/team-expenses-app.check-in-record",
      defaultLimit: null,
    } as const,
    leadsTo: {
      "screen/team-expenses-app.check-in-record": (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
      "screen/team-expenses-app.home": (): string => "/",
    } as const,
  },
  "screen/team-expenses-app.check-in-record": {
    id: "screen/team-expenses-app.check-in-record",
    route: "/check-ins/{checkInId}",
    archetype: "detail",
    template: "DetailPage",
    href: (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
    offers: ["use-case/health.read-check-in"] as const,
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
      "screen/team-expenses-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
