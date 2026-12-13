// This file is generated from the published OpenAPI document. Do not edit it by hand.
import { client, type Options } from "./client.gen";
import type {
  ApproveExpenseData,
  ApproveExpenseResponse,
  AttachReceiptData,
  AttachReceiptResponse,
  ErasePersonalDataData,
  ErasePersonalDataResponse,
  ChangeReceiptThresholdData,
  ChangeReceiptThresholdResponse,
  ChangeReminderPreferenceData,
  ChangeReminderPreferenceResponse,
  ExportExpensesResponse,
  ListExpensesData,
  ListExpensesResponse,
  ListReimbursedExpensesResponse,
  RefuseExpenseData,
  RefuseExpenseResponse,
  ReimburseExpenseData,
  ReadExpenseData,
  ReadExpenseResponse,
  ReimburseExpenseResponse,
  SubmitExpenseData,
  SubmitExpenseResponse,
} from "./types.gen";

export const submitExpense = <ThrowOnError extends boolean = false>(options: Options<SubmitExpenseData, ThrowOnError>) =>
  (options.client ?? client).post<SubmitExpenseResponse, unknown, ThrowOnError>({
    url: "/api/expenses",
    ...options,
  });

export const listExpenses = <ThrowOnError extends boolean = false>(options: Options<ListExpensesData, ThrowOnError> = {}) =>
  (options.client ?? client).get<ListExpensesResponse, unknown, ThrowOnError>({
    url: "/api/expenses",
    ...options,
  });

export const readExpense = <ThrowOnError extends boolean = false>(options: Options<ReadExpenseData, ThrowOnError>) =>
  (options.client ?? client).get<ReadExpenseResponse, unknown, ThrowOnError>({
    url: `/api/expenses/${options.path?.expenseId}`,
    ...options,
  });

export const approveExpense = <ThrowOnError extends boolean = false>(options: Options<ApproveExpenseData, ThrowOnError>) =>
  (options.client ?? client).post<ApproveExpenseResponse, unknown, ThrowOnError>({
    url: `/api/expenses/${options.path?.expenseId}:approve`,
    ...options,
  });

export const refuseExpense = <ThrowOnError extends boolean = false>(options: Options<RefuseExpenseData, ThrowOnError>) =>
  (options.client ?? client).post<RefuseExpenseResponse, unknown, ThrowOnError>({
    url: `/api/expenses/${options.path?.expenseId}:refuse?reason=${encodeURIComponent(options.query?.reason ?? "")}`,
    ...options,
  });

export const reimburseExpense = <ThrowOnError extends boolean = false>(options: Options<ReimburseExpenseData, ThrowOnError>) =>
  (options.client ?? client).post<ReimburseExpenseResponse, unknown, ThrowOnError>({
    url: `/api/expenses/${options.path?.expenseId}:reimburse`,
    ...options,
  });

export const erasePersonalData = <ThrowOnError extends boolean = false>(options: Options<ErasePersonalDataData, ThrowOnError>) =>
  (options.client ?? client).post<ErasePersonalDataResponse, unknown, ThrowOnError>({
    url: `/api/expenses/${options.path?.expenseId}:erase`,
    ...options,
  });

export const attachReceipt = <ThrowOnError extends boolean = false>(options: Options<AttachReceiptData, ThrowOnError>) =>
  (options.client ?? client).post<AttachReceiptResponse, unknown, ThrowOnError>({
    url: `/api/receipts?receiptId=${encodeURIComponent(options.query?.receiptId ?? "")}&expenseId=${encodeURIComponent(options.query?.expenseId ?? "")}`,
    ...options,
  });

export const listReimbursedExpenses = <ThrowOnError extends boolean = false>(options: Options<never, ThrowOnError> = {}) =>
  (options.client ?? client).get<ListReimbursedExpensesResponse, unknown, ThrowOnError>({
    url: "/api/reimbursed-expenses",
    ...options,
  });

export const exportExpenses = <ThrowOnError extends boolean = false>(options: Options<never, ThrowOnError> = {}) =>
  (options.client ?? client).post<ExportExpensesResponse, unknown, ThrowOnError>({
    url: "/api/expenses:export",
    ...options,
  });

export const changeReceiptThreshold = <ThrowOnError extends boolean = false>(options: Options<ChangeReceiptThresholdData, ThrowOnError>) =>
  (options.client ?? client).put<ChangeReceiptThresholdResponse, unknown, ThrowOnError>({
    url: `/api/policies/receipt-threshold?threshold=${encodeURIComponent(options.query?.threshold ?? "")}&currency=${encodeURIComponent(options.query?.currency ?? "")}`,
    ...options,
  });

export const changeReminderPreference = <ThrowOnError extends boolean = false>(options: Options<ChangeReminderPreferenceData, ThrowOnError>) =>
  (options.client ?? client).put<ChangeReminderPreferenceResponse, unknown, ThrowOnError>({
    url: `/api/reminder-preferences/${encodeURIComponent(options.path?.managerId ?? "")}?receivesReminders=${String(options.query?.receivesReminders ?? false)}&reason=${encodeURIComponent(options.query?.reason ?? "")}`,
    ...options,
  });
