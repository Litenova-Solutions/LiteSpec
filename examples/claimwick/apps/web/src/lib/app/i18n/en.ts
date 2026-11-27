// The English dictionary of the Claimwick web frontend. Every sentence the
// console shows lives here, one file per locale, so each copy call site reads
// the same fill and fallback from one home.
import { z } from "zod";

export const words = {
  expenses: {
    listTitle: "Expenses",
    listCaption: "Your expenses, newest first",
    loadingList: "Loading expenses.",
    listFailed: "The expenses could not be loaded. Try again in a moment.",
    newTitle: "New expense",
    receiptRule: "Expenses above EUR 25.00 need a receipt.",
    submitFailed: "The expense could not be submitted. Try again.",
    approveFailed: "The expense could not be approved. Try again in a moment.",
    refuseFailed: "The expense could not be refused. Try again in a moment.",
    attachFailed: "The receipt could not be attached. Try again in a moment.",
    reimburseFailed: "The expense could not be reimbursed. Try again in a moment.",
    eraseFailed: "The personal data could not be erased. Try again in a moment.",
    recordLoading: "Loading expense.",
    recordFailed: "The expense could not be loaded. Try again in a moment.",
    recordMissing: "This expense does not exist.",
  },
} as const;

// The refusal sentence for each recorded refusal code, keyed first by the
// command that failed and then by the problem code the API reported.
export const refusalSentences: Record<string, Record<string, string>> = {
  submit: {
    "https://claimwick.dev/problems/receipt-missing": "Attach the receipt for this expense, then submit again.",
    "spending.receipt-missing": "Attach the receipt for this expense, then submit again.",
  },
  approve: {
    "https://claimwick.dev/problems/own-expense": "You submitted this expense, so another manager must decide it.",
    "spending.own-expense": "You submitted this expense, so another manager must decide it.",
    "https://claimwick.dev/problems/not-submitted": "This expense is already decided, so there is nothing to approve.",
    "spending.not-submitted": "This expense is already decided, so there is nothing to approve.",
  },
  refuse: {
    "https://claimwick.dev/problems/not-submitted": "This expense is already decided, so there is nothing to refuse.",
    "spending.not-submitted": "This expense is already decided, so there is nothing to refuse.",
  },
  attach: {
    "https://claimwick.dev/problems/expense-decided": "This expense is already decided, so it takes no more receipts.",
    "spending.expense-decided": "This expense is already decided, so it takes no more receipts.",
  },
  reimburse: {
    "https://claimwick.dev/problems/not-approved": "This expense is not approved yet, so it cannot be reimbursed.",
    "spending.not-approved": "This expense is not approved yet, so it cannot be reimbursed.",
    "https://claimwick.dev/problems/already-reimbursed": "This expense is already reimbursed.",
    "spending.already-reimbursed": "This expense is already reimbursed.",
  },
  erase: {
    "https://claimwick.dev/problems/retention-not-ended":
      "The retention of this expense has not ended, so its personal data stays.",
    "spending.retention-not-ended": "The retention of this expense has not ended, so its personal data stays.",
  },
};

const problemShape = z.object({ type: z.string().optional(), code: z.string().optional() });

// The refusal sentence for a failed command, or the fallback when the failure
// is not a recorded refusal, such as a lost connection. The problem payload
// is narrowed through a Zod shape instead of a cast.
export function refusalSentence(problem: unknown, sentences: Record<string, string>, fallback: string): string {
  const parsed = problemShape.safeParse(problem);
  if (parsed.success) {
    for (const field of [parsed.data.type, parsed.data.code]) {
      if (field !== undefined) {
        const sentence = sentences[field];
        if (sentence !== undefined) {
          return sentence;
        }
      }
    }
  }
  return fallback;
}
