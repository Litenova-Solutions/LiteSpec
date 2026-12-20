// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const refusals = [
] as const;
export type RefusalCode = (typeof refusals)[number];
export const refusalMeanings: Record<RefusalCode, string> = {};
export type CreateTodoListRefusalCode = "tasks.todo-list-already-exists";
export type CreateTodoListRefusalMessages = Record<CreateTodoListRefusalCode, string>;
export const createTodoListRefusals = {
  "en": {
    "tasks.todo-list-already-exists": "",
  },
} as const satisfies Record<"en", CreateTodoListRefusalMessages>;
export const useCaseRefusals = {
  "use-case/tasks.create-todo-list": createTodoListRefusals,
} as const;
