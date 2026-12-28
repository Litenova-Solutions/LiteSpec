import type {
  ApproveExpenseClaimResponse,
  DraftExpenseClaimRequest,
  DraftExpenseClaimResponse,
  ListExpenseClaimsResponseItem,
  ProblemDetails,
  SubmitExpenseClaimResponse,
} from './types.gen.js';

export type ApiResult<T> =
  | { ok: true; data: T }
  | { ok: false; problem: ProblemDetails };

async function requestJson<T>(url: string, init?: RequestInit): Promise<ApiResult<T>> {
  const response = await fetch(url, {
    headers: { 'content-type': 'application/json', ...init?.headers },
    ...init,
  });

  if (response.ok) {
    return { ok: true, data: (await response.json()) as T };
  }

  let problem: ProblemDetails = { title: response.statusText, status: response.status };
  try {
    problem = (await response.json()) as ProblemDetails;
  } catch {
    // Keep HTTP status fallback when response has no JSON body.
  }

  return { ok: false, problem };
}

export function listExpenseClaims(baseUrl = ''): Promise<ApiResult<ListExpenseClaimsResponseItem[]>> {
  return requestJson<ListExpenseClaimsResponseItem[]>(`${baseUrl}/api/spending/claims`);
}

export function draftExpenseClaim(
  body: DraftExpenseClaimRequest,
  baseUrl = '',
): Promise<ApiResult<DraftExpenseClaimResponse>> {
  return requestJson<DraftExpenseClaimResponse>(`${baseUrl}/api/spending/claims`, {
    method: 'POST',
    body: JSON.stringify(body),
  });
}

export function submitExpenseClaim(
  claimId: string,
  baseUrl = '',
): Promise<ApiResult<SubmitExpenseClaimResponse>> {
  return requestJson<SubmitExpenseClaimResponse>(`${baseUrl}/api/spending/claims/${claimId}/submit`, {
    method: 'POST',
  });
}

export function approveExpenseClaim(
  claimId: string,
  baseUrl = '',
): Promise<ApiResult<ApproveExpenseClaimResponse>> {
  return requestJson<ApproveExpenseClaimResponse>(`${baseUrl}/api/spending/claims/${claimId}/approve`, {
    method: 'POST',
  });
}
