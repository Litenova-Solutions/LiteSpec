export interface DraftExpenseClaimRequest {
  title: string;
  amount: number;
  currencyCode?: string;
  receiptReference?: string | null;
}

export interface DraftExpenseClaimResponse {
  claimId: string;
  title: string;
  state: string;
}

export interface SubmitExpenseClaimResponse {
  claimId: string;
  state: string;
  submittedAt: string;
}

export interface ApproveExpenseClaimResponse {
  claimId: string;
  state: string;
  approvedAt: string;
}

export interface ListExpenseClaimsResponseItem {
  claimId: string;
  title: string;
  amount: number;
  currency: string;
  receiptReference: string;
  state: string;
  draftedAt: string;
}

export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
}
