// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const entryPointFormats = {
  money: "code-and-decimals-with-the-column-totals-at-the-foot",
  moment: "grouped-by-day-so-the-column-is-the-day",
} as const;
export const screens = {
  "screen/library-app.start": {
    id: "screen/library-app.start",
    route: "/",
    archetype: "landing",
    template: "LandingPage",
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/",
    offers: [] as const,
    permissions: [] as const,
    states: [] as const,
    operations: {} as const,
    leadsTo: {
      "screen/library-app.sign-in": (): string => "/sign-in",
    } as const,
  },
  "screen/library-app.place-hold": {
    id: "screen/library-app.place-hold",
    route: "/holds/new",
    archetype: "wizard",
    template: "WizardPage",
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/holds/new",
    offers: ["use-case/lending.place-hold"] as const,
    permissions: ["permission/place-hold"] as const,
    states: ["refused"] as const,
    operations: {
      "use-case/lending.place-hold": {
        operationId: "PlaceHold",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.hold-already-waiting", "not-found"] as const,
      },
    } as const,
    form: {
      command: "use-case/lending.place-hold",
      fields: [
        { name: "copyId", kind: "id", required: true, identifies: "aggregate/lending.copy" },
      ] as const,
    } as const,
    forms: [
      {
        command: "use-case/lending.place-hold",
        fields: [
          { name: "copyId", kind: "id", required: true, identifies: "aggregate/lending.copy" },
        ] as const,
      },
    ] as const,
    leadsTo: {
      "screen/library-app.loans": (): string => "/loans",
    } as const,
  },
  "screen/library-app.loans": {
    id: "screen/library-app.loans",
    route: "/loans",
    archetype: "home",
    template: "HomePage",
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/loans",
    offers: ["use-case/lending.borrow-copy", "use-case/lending.cancel-hold", "use-case/lending.extend-loan", "use-case/lending.list-loans", "use-case/lending.place-hold", "use-case/lending.register-copy", "use-case/lending.retire-copy", "use-case/lending.return-copy"] as const,
    permissions: ["permission/borrow-copy", "permission/manage-copies", "permission/place-hold", "permission/read-loans"] as const,
    states: ["empty", "loading", "error"] as const,
    operations: {
      "use-case/lending.borrow-copy": {
        operationId: "BorrowCopy",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.copy-not-available", "not-found"] as const,
      },
      "use-case/lending.cancel-hold": {
        operationId: "CancelHold",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.hold-not-waiting", "not-found"] as const,
      },
      "use-case/lending.extend-loan": {
        operationId: "ExtendLoan",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.extension-refused", "not-found"] as const,
      },
      "use-case/lending.list-loans": {
        operationId: "ListLoans",
        kind: "query",
        refusals: ["authorization.forbidden"] as const,
        queryKey: ["lending", "list-loans"] as const,
      },
      "use-case/lending.place-hold": {
        operationId: "PlaceHold",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.hold-already-waiting", "not-found"] as const,
      },
      "use-case/lending.register-copy": {
        operationId: "RegisterCopy",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.copy-already-registered", "not-found"] as const,
      },
      "use-case/lending.retire-copy": {
        operationId: "RetireCopy",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.copy-on-loan", "not-found"] as const,
      },
      "use-case/lending.return-copy": {
        operationId: "ReturnCopy",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.loan-not-active", "not-found"] as const,
      },
    } as const,
    leadsTo: {
      "screen/library-app.loan": (params: { loan: string | number }): string => `/loans/${params.loan}`,
      "screen/library-app.place-hold": (): string => "/holds/new",
      "screen/library-app.shelf-check": (): string => "/shelf-check",
    } as const,
  },
  "screen/library-app.loan": {
    id: "screen/library-app.loan",
    route: "/loans/{loan}",
    archetype: "detail",
    template: "DetailPage",
    shell: "DetailScreenShell",
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (params: { loan: string | number }): string => `/loans/${params.loan}`,
    offers: ["use-case/lending.read-loan"] as const,
    permissions: ["permission/read-loans"] as const,
    states: ["loading", "not-found", "error"] as const,
    operations: {
      "use-case/lending.read-loan": {
        operationId: "ReadLoan",
        kind: "query",
        refusals: ["authorization.forbidden", "not-found"] as const,
        queryKey: ["lending", "read-loan"] as const,
      },
    } as const,
    detail: {
      read: "use-case/lending.read-loan",
      identity: "loan",
      facts: [
        { name: "loan", kind: "id" },
        { name: "copy", kind: "id" },
        { name: "reader", kind: "text" },
        { name: "dueDate", kind: "date" },
      ] as const,
    } as const,
    leadsTo: {} as const,
  },
  "screen/library-app.shelf-check": {
    id: "screen/library-app.shelf-check",
    route: "/shelf-check",
    archetype: "custom",
    template: "PageFrame",
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/shelf-check",
    offers: ["use-case/lending.register-copy", "use-case/lending.retire-copy"] as const,
    permissions: ["permission/manage-copies"] as const,
    states: [] as const,
    operations: {
      "use-case/lending.register-copy": {
        operationId: "RegisterCopy",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.copy-already-registered", "not-found"] as const,
      },
      "use-case/lending.retire-copy": {
        operationId: "RetireCopy",
        kind: "command",
        refusals: ["authorization.forbidden", "lending.copy-on-loan", "not-found"] as const,
      },
    } as const,
    leadsTo: {} as const,
  },
  "screen/library-app.sign-in": {
    id: "screen/library-app.sign-in",
    route: "/sign-in",
    archetype: "auth",
    template: "AuthPage",
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/sign-in",
    offers: [] as const,
    permissions: [] as const,
    states: ["refused"] as const,
    operations: {} as const,
    leadsTo: {
      "screen/library-app.loans": (): string => "/loans",
    } as const,
  },
} as const;
export type ScreenId = keyof typeof screens;
export type ScreenContract = (typeof screens)[ScreenId];
export type MoneyValue = { amount: string; currency: string };
export type TemplateValue = string | number | boolean | MoneyValue | null;
export type ColumnValue<Kind extends string, Money = MoneyValue> =
  Kind extends "money" ? Money | null :
  Kind extends "number" ? number | null :
  Kind extends "quantity" ? string | number | null :
  Kind extends "status" ? string | boolean | null :
  Kind extends "id" | "date" | "date-time" | "text" ? string | null :
  TemplateValue;
export type RowFor<
  C extends { columns: readonly { name: string; kind: string }[] },
  Money = MoneyValue
> = {
  [Col in C["columns"][number] as Col["name"]]: ColumnValue<Col["kind"], Money>;
};
export type FilterFor<C extends { list: { filters: readonly { name: string }[] } }> =
  C["list"]["filters"][number]["name"];
export type RefusalUnionFor<
  C extends { operations: Record<string, { refusals: readonly string[] }> },
  U extends keyof C["operations"] = keyof C["operations"]
> = C["operations"][U]["refusals"][number];
export type PlaceHoldFormField = (typeof screens)["screen/library-app.place-hold"]["form"]["fields"][number]["name"];
export type PlaceHoldRefusals = RefusalUnionFor<(typeof screens)["screen/library-app.place-hold"]>;
export type LoansRefusals = RefusalUnionFor<(typeof screens)["screen/library-app.loans"]>;
export type LoanDetail = Record<(typeof screens)["screen/library-app.loan"]["detail"]["facts"][number]["name"], TemplateValue>;
export type LoanRefusals = RefusalUnionFor<(typeof screens)["screen/library-app.loan"]>;
export type ShelfCheckRefusals = RefusalUnionFor<(typeof screens)["screen/library-app.shelf-check"]>;
