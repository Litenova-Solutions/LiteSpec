// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const screens = {
  "screen/__SCOPE__-app.home": {
    id: "screen/__SCOPE__-app.home",
    route: "/",
    archetype: "home",
    href: (): string => "/",
    offers: ["use-case/health.list-check-ins"] as const,
    permissions: [] as const,
    columns: [
      { name: "checkInId", kind: "id" },
      { name: "recordedAt", kind: "date-time" },
      { name: "note", kind: "text" },
      { name: "state", kind: "text" },
    ] as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
  "screen/__SCOPE__-app.check-in-list": {
    id: "screen/__SCOPE__-app.check-in-list",
    route: "/check-ins",
    archetype: "list",
    href: (): string => "/check-ins",
    offers: ["use-case/health.list-check-ins"] as const,
    permissions: [] as const,
    columns: [
      { name: "checkInId", kind: "id" },
      { name: "recordedAt", kind: "date-time" },
      { name: "note", kind: "text" },
      { name: "state", kind: "text" },
    ] as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-record": (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
      "screen/__SCOPE__-app.home": (): string => "/",
    } as const,
  },
  "screen/__SCOPE__-app.check-in-record": {
    id: "screen/__SCOPE__-app.check-in-record",
    route: "/check-ins/{checkInId}",
    archetype: "detail",
    href: (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
    offers: ["use-case/health.read-check-in"] as const,
    permissions: [] as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
