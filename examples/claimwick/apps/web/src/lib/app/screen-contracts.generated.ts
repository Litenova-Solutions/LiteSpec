// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const screens = {
  "screen/claimwick-app.expense-list": {
    id: "screen/claimwick-app.expense-list",
    route: "/expenses",
    archetype: "list",
    href: (): string => "/expenses",
    offers: ["use-case/spending.list-expenses", "use-case/spending.submit-expense"] as const,
    permissions: ["permission/list-expenses", "permission/request-expense"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
      "screen/claimwick-app.new-expense": (): string => "/expenses/new",
    } as const,
  },
  "screen/claimwick-app.new-expense": {
    id: "screen/claimwick-app.new-expense",
    route: "/expenses/new",
    archetype: "form",
    href: (): string => "/expenses/new",
    offers: ["use-case/spending.list-expenses", "use-case/spending.submit-expense"] as const,
    permissions: ["permission/list-expenses", "permission/request-expense"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
  "screen/claimwick-app.expense-record": {
    id: "screen/claimwick-app.expense-record",
    route: "/expenses/{expenseId}",
    archetype: "detail",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    offers: ["use-case/spending.approve-expense", "use-case/spending.attach-receipt", "use-case/spending.list-expenses", "use-case/spending.read-expense", "use-case/spending.refuse-expense", "use-case/spending.reimburse-expense"] as const,
    permissions: ["permission/approve-expense", "permission/list-expenses", "permission/post-reimbursement", "permission/read-expense", "permission/request-expense"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-decision": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/decision`,
      "screen/claimwick-app.expense-erasure": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/erasure`,
      "screen/claimwick-app.expense-list": (): string => "/expenses",
    } as const,
  },
  "screen/claimwick-app.expense-decision": {
    id: "screen/claimwick-app.expense-decision",
    route: "/expenses/{expenseId}/decision",
    archetype: "workbench",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/decision`,
    offers: ["use-case/spending.approve-expense", "use-case/spending.list-expenses", "use-case/spending.read-expense", "use-case/spending.refuse-expense"] as const,
    permissions: ["permission/approve-expense", "permission/list-expenses", "permission/read-expense"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
  "screen/claimwick-app.expense-erasure": {
    id: "screen/claimwick-app.expense-erasure",
    route: "/expenses/{expenseId}/erasure",
    archetype: "form",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/erasure`,
    offers: ["use-case/spending.erase-personal-data"] as const,
    permissions: ["permission/remove-personal-data"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
