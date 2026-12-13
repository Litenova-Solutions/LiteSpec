// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const entryPointFormats = {
  money: "code-and-the-currency-s-own-decimals",
  moment: "one-form-per-table-with-the-zone-stated-once",
} as const;
export const screens = {
  "screen/claimwick-app.home": {
    id: "screen/claimwick-app.home",
    route: "/",
    archetype: "home",
    template: "HomePage",
    href: (): string => "/",
    offers: ["use-case/spending.list-expenses"] as const,
    permissions: ["permission/list-expenses"] as const,
    states: ["loading", "empty", "error"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
      "screen/claimwick-app.new-expense": (): string => "/expenses/new",
      "screen/claimwick-app.report": (): string => "/reports",
      "screen/claimwick-app.settings": (): string => "/settings",
    } as const,
  },
  "screen/claimwick-app.expense-list": {
    id: "screen/claimwick-app.expense-list",
    route: "/expenses",
    archetype: "list",
    template: "ListPage",
    href: (): string => "/expenses",
    offers: ["use-case/spending.list-expenses", "use-case/spending.submit-expense"] as const,
    permissions: ["permission/list-expenses", "permission/request-expense"] as const,
    states: ["first-use", "no-results", "loading", "error"] as const,
    columns: [
      { name: "expenseId", kind: "id" },
      { name: "description", kind: "text" },
      { name: "amount", kind: "money" },
      { name: "state", kind: "status" },
      { name: "submittedAt", kind: "date-time" },
      { name: "hasReceipt", kind: "status" },
    ] as const,
    list: {
      filters: [
        { name: "state", choices: ["Submitted", "Approved", "Refused", "Reimbursed", "Erased"] as const },
      ] as const,
      identity: "expenseId",
      rowOpens: "screen/claimwick-app.expense-record",
      defaultLimit: 25,
    } as const,
    leadsTo: {
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
      "screen/claimwick-app.new-expense": (): string => "/expenses/new",
    } as const,
  },
  "screen/claimwick-app.new-expense": {
    id: "screen/claimwick-app.new-expense",
    route: "/expenses/new",
    archetype: "form",
    template: "FormPage",
    href: (): string => "/expenses/new",
    offers: ["use-case/spending.list-expenses", "use-case/spending.submit-expense"] as const,
    permissions: ["permission/list-expenses", "permission/request-expense"] as const,
    states: ["submitting", "refused", "error"] as const,
    form: {
      command: "use-case/spending.submit-expense",
      fields: [
        { name: "amount", kind: "decimal", required: true },
        { name: "currency", kind: "text", required: true },
        { name: "description", kind: "text", required: true },
        { name: "receipt", kind: "id", required: false, identifies: "aggregate/spending.receipt" },
      ] as const,
    } as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
      "screen/claimwick-app.expense-submitted": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/submitted`,
    } as const,
  },
  "screen/claimwick-app.expense-record": {
    id: "screen/claimwick-app.expense-record",
    route: "/expenses/{expenseId}",
    archetype: "detail",
    template: "DetailPage",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    offers: ["use-case/spending.approve-expense", "use-case/spending.attach-receipt", "use-case/spending.list-expenses", "use-case/spending.read-expense", "use-case/spending.refuse-expense", "use-case/spending.reimburse-expense"] as const,
    permissions: ["permission/approve-expense", "permission/list-expenses", "permission/post-reimbursement", "permission/read-expense", "permission/request-expense"] as const,
    states: ["loading", "not-found", "refused"] as const,
    detail: {
      read: "use-case/spending.read-expense",
      identity: "expenseId",
      facts: [
        { name: "expenseId", kind: "id" },
        { name: "description", kind: "text" },
        { name: "state", kind: "text" },
      ] as const,
    } as const,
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
    template: "WorkbenchPage",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/decision`,
    offers: ["use-case/spending.approve-expense", "use-case/spending.list-expenses", "use-case/spending.read-expense", "use-case/spending.refuse-expense"] as const,
    permissions: ["permission/approve-expense", "permission/list-expenses", "permission/read-expense"] as const,
    states: ["loading", "not-found", "refused"] as const,
    workbench: {
      read: "use-case/spending.read-expense",
      identity: "expenseId",
      facts: [
        { name: "expenseId", kind: "id" },
        { name: "description", kind: "text" },
        { name: "state", kind: "text" },
      ] as const,
      decisions: [
        {
          command: "use-case/spending.approve-expense",
          fields: [
            { name: "expense", kind: "id", required: true, identifies: "aggregate/spending.expense" },
          ] as const,
        },
        {
          command: "use-case/spending.refuse-expense",
          fields: [
            { name: "expense", kind: "id", required: true, identifies: "aggregate/spending.expense" },
            { name: "reason", kind: "text", required: true },
          ] as const,
        },
      ] as const,
    } as const,
    leadsTo: {
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
  "screen/claimwick-app.expense-erasure": {
    id: "screen/claimwick-app.expense-erasure",
    route: "/expenses/{expenseId}/erasure",
    archetype: "form",
    template: "FormPage",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/erasure`,
    offers: ["use-case/spending.erase-personal-data"] as const,
    permissions: ["permission/remove-personal-data"] as const,
    states: ["submitting", "refused", "error"] as const,
    form: {
      command: "use-case/spending.erase-personal-data",
      fields: [
        { name: "expense", kind: "id", required: true, identifies: "aggregate/spending.expense" },
      ] as const,
    } as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
  "screen/claimwick-app.expense-submitted": {
    id: "screen/claimwick-app.expense-submitted",
    route: "/expenses/{expenseId}/submitted",
    archetype: "outcome",
    template: "OutcomePage",
    href: (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}/submitted`,
    offers: ["use-case/spending.list-expenses"] as const,
    permissions: ["permission/list-expenses"] as const,
    states: ["loading", "not-found", "error"] as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
  "screen/claimwick-app.report": {
    id: "screen/claimwick-app.report",
    route: "/reports",
    archetype: "report",
    template: "ReportPage",
    href: (): string => "/reports",
    offers: ["use-case/reporting.list-reimbursed-expenses", "use-case/spending.export-expenses"] as const,
    permissions: ["permission/export-expenses", "permission/list-reimbursed-expenses"] as const,
    states: ["loading", "empty", "error", "refused"] as const,
    report: {
      query: "use-case/reporting.list-reimbursed-expenses",
      parameters: [] as const,
      columns: [
        { name: "expenseId", kind: "id" },
        { name: "employeeId", kind: "id" },
        { name: "amount", kind: "quantity" },
        { name: "currency", kind: "text" },
        { name: "reimbursedAt", kind: "date-time" },
      ] as const,
      exports: [] as const,
    } as const,
    leadsTo: {
      "screen/claimwick-app.expense-record": (params: { expenseId: string | number }): string => `/expenses/${params.expenseId}`,
    } as const,
  },
  "screen/claimwick-app.settings": {
    id: "screen/claimwick-app.settings",
    route: "/settings",
    archetype: "settings",
    template: "SettingsPage",
    href: (): string => "/settings",
    offers: ["use-case/spending.change-receipt-threshold", "use-case/spending.change-reminder-preference"] as const,
    permissions: ["permission/manage-policy", "permission/manage-reminder-preference"] as const,
    states: ["submitting", "refused", "error"] as const,
    settings: {
      sections: [
        {
          command: "use-case/spending.change-receipt-threshold",
          fields: [
            { name: "threshold", kind: "money", required: true },
          ] as const,
        },
        {
          command: "use-case/spending.change-reminder-preference",
          fields: [
            { name: "manager", kind: "id", required: true, identifies: "actor/manager" },
            { name: "receivesReminders", kind: "boolean", required: true },
            { name: "reason", kind: "text", required: false },
          ] as const,
        },
      ] as const,
    } as const,
    leadsTo: {
      "screen/claimwick-app.expense-list": (): string => "/expenses",
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
