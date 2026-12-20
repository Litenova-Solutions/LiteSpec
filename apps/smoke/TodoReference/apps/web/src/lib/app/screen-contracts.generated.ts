// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const screens = {
  "screen/todo-web.todo-list": {
    id: "screen/todo-web.todo-list",
    route: "/todos",
    archetype: "",
    template: "PageFrame",
    shell: null,
    transport: "api-client",
    offlineCapable: false,
    searchParameters: [] as const,
    href: (): string => "/todos",
    offers: [] as const,
    permissions: [] as const,
    states: ["loading", "empty", "ready", "error"] as const,
    operations: {} as const,
    leadsTo: {} as const,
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
