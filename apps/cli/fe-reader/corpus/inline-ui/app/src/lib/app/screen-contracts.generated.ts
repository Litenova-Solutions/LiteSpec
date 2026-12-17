export const screens = {
  "screen/web.invoice-list": {
    id: "screen/web.invoice-list",
    route: "/invoices",
    archetype: "list",
    href: (): string => "/invoices",
    offers: ["use-case/billing.list-invoices"] as const,
    permissions: [] as const,
    leadsTo: {
      "screen/web.invoice-new": {
        href: (): string => "/invoices/new",
      },
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
