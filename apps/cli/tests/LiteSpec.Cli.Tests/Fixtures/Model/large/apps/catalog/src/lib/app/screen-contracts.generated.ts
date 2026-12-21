// Written by litespec sync from the records. Edit the records, then run litespec sync.
/** @implements screen/library-app.start */
/** @implements screen/library-app.place-hold */
/** @implements screen/library-app.loans */
/** @implements screen/library-app.loan */
/** @implements screen/library-app.shelf-check */
/** @implements screen/library-app.sign-in */
import { libraryAppStartContract } from "./screen-contracts/library-app-start.generated";
import { libraryAppPlaceHoldContract } from "./screen-contracts/library-app-place-hold.generated";
import { libraryAppLoansContract } from "./screen-contracts/library-app-loans.generated";
import { libraryAppLoanContract } from "./screen-contracts/library-app-loan.generated";
import { libraryAppShelfCheckContract } from "./screen-contracts/library-app-shelf-check.generated";
import { libraryAppSignInContract } from "./screen-contracts/library-app-sign-in.generated";

export { entryPointFormats } from "./screen-contracts/shared.generated";
export type { ColumnValue, FilterFor, MoneyValue, RefusalUnionFor, RowFor, ScreenContract, ScreenId, TemplateValue } from "./screen-contracts/shared.generated";

export const screens = {
  "screen/library-app.start": libraryAppStartContract,
  "screen/library-app.place-hold": libraryAppPlaceHoldContract,
  "screen/library-app.loans": libraryAppLoansContract,
  "screen/library-app.loan": libraryAppLoanContract,
  "screen/library-app.shelf-check": libraryAppShelfCheckContract,
  "screen/library-app.sign-in": libraryAppSignInContract,
} as const;

export type { PlaceHoldFormField, PlaceHoldRefusals } from "./screen-contracts/library-app-place-hold.generated";

export type { LoansRefusals } from "./screen-contracts/library-app-loans.generated";

export type { LoanDetail, LoanRefusals } from "./screen-contracts/library-app-loan.generated";

export type { ShelfCheckRefusals } from "./screen-contracts/library-app-shelf-check.generated";
