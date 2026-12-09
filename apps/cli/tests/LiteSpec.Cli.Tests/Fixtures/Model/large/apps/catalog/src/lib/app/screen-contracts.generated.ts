// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const screens = {
  "screen/library-app.loans": {
    id: "screen/library-app.loans",
    route: "/",
    archetype: "home",
    href: (): string => "/",
    offers: ["use-case/lending.borrow-copy", "use-case/lending.cancel-hold", "use-case/lending.extend-loan", "use-case/lending.list-loans", "use-case/lending.place-hold", "use-case/lending.register-copy", "use-case/lending.retire-copy", "use-case/lending.return-copy"] as const,
    permissions: ["permission/borrow-copy", "permission/manage-copies", "permission/place-hold", "permission/read-loans"] as const,
    leadsTo: {
      "screen/library-app.loan": (params: { loan: string | number }): string => `/loans/${params.loan}`,
    } as const,
  },
  "screen/library-app.loan": {
    id: "screen/library-app.loan",
    route: "/loans/{loan}",
    archetype: "detail",
    href: (params: { loan: string | number }): string => `/loans/${params.loan}`,
    offers: ["use-case/lending.read-loan"] as const,
    permissions: ["permission/read-loans"] as const,
    leadsTo: {} as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
