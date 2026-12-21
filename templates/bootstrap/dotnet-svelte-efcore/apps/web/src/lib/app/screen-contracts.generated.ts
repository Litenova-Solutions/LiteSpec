// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/__SCOPE__-app.home */
/** @implements screen/__SCOPE__-app.check-in-list */
/** @implements screen/__SCOPE__-app.check-in-record */
import { teamExpensesAppHomeContract } from "./screen-contracts/__SCOPE__-app-home.generated";
import { teamExpensesAppCheckInListContract } from "./screen-contracts/__SCOPE__-app-check-in-list.generated";
import { teamExpensesAppCheckInRecordContract } from "./screen-contracts/__SCOPE__-app-check-in-record.generated";

export { entryPointFormats } from "./screen-contracts/shared.generated";
export type { ColumnValue, FilterFor, MoneyValue, RefusalUnionFor, RowFor, ScreenContract, ScreenId, TemplateValue } from "./screen-contracts/shared.generated";

export const screens = {
  "screen/__SCOPE__-app.home": teamExpensesAppHomeContract,
  "screen/__SCOPE__-app.check-in-list": teamExpensesAppCheckInListContract,
  "screen/__SCOPE__-app.check-in-record": teamExpensesAppCheckInRecordContract,
} as const;

export type { HomeRefusals } from "./screen-contracts/__SCOPE__-app-home.generated";

export type { CheckInListRow, CheckInListFilter, CheckInListRefusals } from "./screen-contracts/__SCOPE__-app-check-in-list.generated";

export type { CheckInRecordDetail, CheckInRecordRefusals } from "./screen-contracts/__SCOPE__-app-check-in-record.generated";
