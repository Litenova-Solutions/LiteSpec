// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/todo-web.todo-list */
export const todoWebTodoListContract = {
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
} as const;
