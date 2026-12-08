// The typed entry point of the Claimwick API client: the generated transport,
// operations and their types. Routes call the operations through their
// spending module entry point, never past it.
export { client } from "./generated/client.gen.ts";
export {
  approveExpense,
  attachReceipt,
  erasePersonalData,
  listExpenses,
  refuseExpense,
  reimburseExpense,
  submitExpense,
} from "./generated/sdk.gen.ts";
export type {
  ApproveExpenseResponse,
  AttachReceiptResponse,
  ErasePersonalDataResponse,
  ExpenseRow,
  ListExpensesData,
  ListExpensesResponse,
  RefuseExpenseResponse,
  ReimburseExpenseResponse,
  SubmitExpenseData,
  SubmitExpenseResponse,
} from "./generated/types.gen.ts";
