// This file is generated from the published OpenAPI document. Do not edit it by hand.

export type Money = {
  amount: string;
  currency: string;
};

export type SubmitExpenseData = {
  body: {
    description: string;
    amount: string;
    currency: string;
    receiptId?: string | null;
  };
};

export type SubmitExpenseResponse = {
  expenseId: string;
};

export type ExpenseRow = {
  expenseId: string;
  description: string;
  amount: Money;
  state: string;
  submittedAt: string;
  hasReceipt: boolean;
};

export type ListExpensesResponse = {
  expenses: ExpenseRow[];
};

export type ListExpensesData = {
  query?: {
    state?: "Submitted" | "Approved" | "Refused" | "Reimbursed" | "Erased";
  };
};

export type ReadExpenseData = {
  path: {
    expenseId: string;
  };
};

export type ReadExpenseResponse = {
  expenseId: string;
  description: string;
  state: string;
  amount: Money;
  submittedAt: string;
  approval?: {
    approvedAt: string;
    approvedBy: string;
  } | null;
};

export type ApproveExpenseData = {
  path: {
    expenseId: string;
  };
};

export type ApproveExpenseResponse = unknown;

export type RefuseExpenseData = {
  path: {
    expenseId: string;
  };
  query: {
    reason: string;
  };
};

export type RefuseExpenseResponse = unknown;

export type ReimburseExpenseData = {
  path: {
    expenseId: string;
  };
};

export type ReimburseExpenseResponse = unknown;

export type ErasePersonalDataData = {
  path: {
    expenseId: string;
  };
};

export type ErasePersonalDataResponse = unknown;

export type AttachReceiptData = {
  query: {
    receiptId: string;
    expenseId: string;
  };
};

export type AttachReceiptResponse = unknown;

export type ReimbursedExpenseRow = {
  expenseId: string;
  employeeId: string | null;
  amount: number;
  currency: string;
  reimbursedAt: string;
};

export type ListReimbursedExpensesResponse = {
  expenses: ReimbursedExpenseRow[];
};

export type ExportExpenseRow = {
  expenseId: string;
  amount: number;
  currency: string;
  approver: string;
  approvedAt: string;
};

export type ExportExpensesResponse = {
  rows: ExportExpenseRow[];
};

export type ProblemDetails = {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
};

export type ChangeReceiptThresholdData = {
  query: {
    threshold: string;
    currency: string;
  };
};

export type ChangeReceiptThresholdResponse = unknown;

export type ChangeReminderPreferenceData = {
  path: {
    managerId: string;
  };
  query: {
    receivesReminders: boolean;
    reason?: string;
  };
};

export type ChangeReminderPreferenceResponse = unknown;
