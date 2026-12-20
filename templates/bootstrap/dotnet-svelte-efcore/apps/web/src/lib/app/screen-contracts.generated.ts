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
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/",
    offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
    permissions: [] as const,
    states: [] as const,
    operations: {
      "use-case/health.list-check-ins": {
        operationId: "ListCheckIns",
        kind: "query",
        refusals: ["authorization.forbidden", "unauthenticated"] as const,
        queryKey: ["health", "list-check-ins"] as const,
      },
      "use-case/health.read-check-in": {
        operationId: "ReadCheckIn",
        kind: "query",
        refusals: ["authorization.forbidden", "health.check-in-unknown", "not-found", "unauthenticated"] as const,
        queryKey: ["health", "read-check-in"] as const,
      },
      "use-case/health.record-check-in": {
        operationId: "RecordCheckIn",
        kind: "command",
        refusals: ["authorization.forbidden", "not-found", "unauthenticated"] as const,
      },
    } as const,
    leadsTo: {
      "screen/__SCOPE__-app.check-in-list": (): string => "/check-ins",
    } as const,
  },
  "screen/__SCOPE__-app.check-in-list": {
    id: "screen/__SCOPE__-app.check-in-list",
    route: "/check-ins",
    archetype: "list",
    template: "ListPage",
    shell: "ListScreenShell",
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/check-ins",
    offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
    permissions: [] as const,
    states: ["loading", "first-use", "error", "forbidden"] as const,
    operations: {
      "use-case/health.list-check-ins": {
        operationId: "ListCheckIns",
        kind: "query",
        refusals: ["authorization.forbidden", "unauthenticated"] as const,
        queryKey: ["health", "list-check-ins"] as const,
      },
      "use-case/health.read-check-in": {
        operationId: "ReadCheckIn",
        kind: "query",
        refusals: ["authorization.forbidden", "health.check-in-unknown", "not-found", "unauthenticated"] as const,
        queryKey: ["health", "read-check-in"] as const,
      },
      "use-case/health.record-check-in": {
        operationId: "RecordCheckIn",
        kind: "command",
        refusals: ["authorization.forbidden", "not-found", "unauthenticated"] as const,
      },
    } as const,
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
    shell: "DetailScreenShell",
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (params: { checkInId: string | number }): string => `/check-ins/${params.checkInId}`,
    offers: ["use-case/health.list-check-ins", "use-case/health.read-check-in", "use-case/health.record-check-in"] as const,
    permissions: [] as const,
    states: ["loading", "not-found", "error", "forbidden"] as const,
    operations: {
      "use-case/health.list-check-ins": {
        operationId: "ListCheckIns",
        kind: "query",
        refusals: ["authorization.forbidden", "unauthenticated"] as const,
        queryKey: ["health", "list-check-ins"] as const,
      },
      "use-case/health.read-check-in": {
        operationId: "ReadCheckIn",
        kind: "query",
        refusals: ["authorization.forbidden", "health.check-in-unknown", "not-found", "unauthenticated"] as const,
        queryKey: ["health", "read-check-in"] as const,
      },
      "use-case/health.record-check-in": {
        operationId: "RecordCheckIn",
        kind: "command",
        refusals: ["authorization.forbidden", "not-found", "unauthenticated"] as const,
      },
    } as const,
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
export type HomeRefusals = RefusalUnionFor<(typeof screens)["screen/__SCOPE__-app.home"]>;
export type CheckInListRow = RowFor<(typeof screens)["screen/__SCOPE__-app.check-in-list"]>;
export type CheckInListFilter = FilterFor<(typeof screens)["screen/__SCOPE__-app.check-in-list"]>;
export type CheckInListRefusals = RefusalUnionFor<(typeof screens)["screen/__SCOPE__-app.check-in-list"]>;
export type CheckInRecordDetail = Record<(typeof screens)["screen/__SCOPE__-app.check-in-record"]["detail"]["facts"][number]["name"], TemplateValue>;
export type CheckInRecordRefusals = RefusalUnionFor<(typeof screens)["screen/__SCOPE__-app.check-in-record"]>;
