// Written by litespec sync from the records. Edit the records, then run litespec sync.
export const refusals = [
  "reminders.reminder-schedule-not-found",
  "tasks.todo-item-not-found",
  "tasks.todo-list-already-exists",
  "tasks.todo-list-not-found",
] as const;
export type RefusalCode = (typeof refusals)[number];
export const refusalMeanings: Record<RefusalCode, string> = {
  "reminders.reminder-schedule-not-found": "Reminder schedule was not found.",
  "tasks.todo-item-not-found": "Todo item was not found.",
  "tasks.todo-list-already-exists": "Todo list already exists.",
  "tasks.todo-list-not-found": "Todo list was not found.",
};
export type CreateTodoListRefusalCode = "tasks.todo-list-already-exists";
export type CreateTodoListRefusalMessages = Record<CreateTodoListRefusalCode, string>;
export const createTodoListRefusals = {
  "en": {
    "tasks.todo-list-already-exists": "Todo list already exists.",
  },
} as const satisfies Record<"en", CreateTodoListRefusalMessages>;
export const useCaseRefusals = {
  "use-case/tasks.create-todo-list": createTodoListRefusals,
} as const;
