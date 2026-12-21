// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/todo-web.todo-list */
import { todoWebTodoListContract } from "./screen-contracts/todo-web-todo-list.generated";

export type { ColumnValue, FilterFor, MoneyValue, RefusalUnionFor, RowFor, ScreenContract, ScreenId, TemplateValue } from "./screen-contracts/shared.generated";

export const screens = {
  "screen/todo-web.todo-list": todoWebTodoListContract,
} as const;
