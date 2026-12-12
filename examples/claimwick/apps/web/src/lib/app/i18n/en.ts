// The English dictionary of the Claimwick web frontend. Every sentence the
// console shows lives here, one file per locale, so each copy call site reads
// the same fill and fallback from one home.
import { z } from "zod";

export const words = {
  shell: {
    appName: "Claimwick",
    skipToContent: "Skip to main content",
    toggleTheme: "Toggle theme",
  },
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
  screens: {
    "expense-list": {
      title: "Expenses",
      primary: "New expense",
      columns: {
        submittedAt: "Submitted",
        description: "Description",
        amount: "Amount",
        state: "State",
        hasReceipt: "Receipt",
      },
      cells: {
        receipt: {
          present: "Receipt attached",
          missing: "No receipt",
        },
      },
      filters: {
        state: {
          label: "State",
          all: "All",
          options: {
            Submitted: "Submitted",
            Approved: "Approved",
            Refused: "Refused",
            Reimbursed: "Reimbursed",
            Erased: "Erased",
          },
        },
      },
      empty: "The list is empty. Start a new expense to submit your first receipt.",
      failed: "The expenses could not be loaded. Try again in a moment.",
    },
    "expense-record": {
      title: "Expense",
      missing: "This expense does not exist.",
      failed: "The expense could not be loaded. Try again in a moment.",
      backToList: "Back to expenses",
      commands: {
        approveExpense: "Approve",
        refuseExpense: "Refuse",
        attachReceipt: "Attach receipt",
        reimburseExpense: "Reimburse",
      },
      sections: {
        expense: {
          title: "Expense",
          expenseId: "Expense",
          submittedAt: "Submitted",
          amount: "Amount",
          state: "State",
        },
      },
    },
    "new-expense": {
      title: "New expense",
      command: "Submit expense",
      cancelTo: "Back to expenses",
      sections: {
        expense: {
          title: "Expense",
          description: "Description",
          amount: "Amount",
          currency: "Currency",
          receipt: "Receipt",
        },
      },
      failed: "The expense could not be submitted. Try again.",
    },
    "expense-erasure": {
      title: "Erase personal data",
      command: "Erase personal data",
      cancelTo: "Back to the expense",
      details:
        "Erasure removes the personal data of this expense once its retention ends. The expense facts stay for the audit trail.",
      dialog: {
        title: "Erase personal data",
        description: "This removes the personal data now. This cannot be undone.",
        confirm: "Erase personal data",
        cancel: "Cancel",
      },
      sections: {
        expense: {
          title: "Expense",
          expense: "Expense",
        },
      },
      failed: "The personal data could not be erased. Try again in a moment.",
    },
    "expense-decision": {
      title: "Expense decision",
      failed: "The expense could not be loaded. Try again in a moment.",
      missing: "This expense does not exist.",
      backToRecord: "Back to the expense record",
      decision: {
        approve: {
          label: "Approve",
          approveExpense: "Approve expense",
          failed: "The expense could not be approved. Try again in a moment.",
        },
        refuse: {
          label: "Refuse",
          refuseExpense: "Refuse expense",
          reason: "Reason",
          refused: "The expense was refused.",
          failed: "The expense could not be refused. Try again in a moment.",
        },
      },
    },
    home: {
      title: "Home",
      description: "What waits for a decision, and what was recently paid out.",
      primary: "New expense",
      links: {
        reports: "Reimbursements",
        settings: "Settings",
      },
      columns: {
        submittedAt: "Submitted",
        description: "Description",
        amount: "Amount",
      },
      waiting: {
        title: "Waiting for a decision",
        empty: "No expense waits for a decision.",
      },
      reimbursed: {
        title: "Recently reimbursed",
        empty: "No expense is reimbursed yet.",
      },
      failed: "The expenses could not be loaded. Try again in a moment.",
    },
    report: {
      title: "Reimbursement Report",
      description: "Every reimbursed expense, newest first, with the employee it was paid to.",
      export: "Export approved expenses",
      exporting: "Exporting",
      columns: {
        reimbursedAt: "Paid on",
        employee: "Employee",
        amount: "Amount",
      },
      empty: "No expense is reimbursed yet.",
      failed: "The report could not be loaded. Try again in a moment.",
      exportFailed: "The approved expenses could not be exported. Try again in a moment.",
    },
    settings: {
      title: "Settings",
      description: "The receipt threshold for the company and your approval reminders.",
      threshold: {
        title: "Receipt threshold",
        description: "An expense above this amount needs its receipt attached.",
        amount: "Amount",
        currency: "Currency",
        command: "Save threshold",
        saved: "The receipt threshold is saved.",
      },
      reminders: {
        title: "Approval reminders",
        receives: "Send me a reminder for a waiting expense",
        reason: "Reason",
        command: "Save preference",
        saved: "Your reminder preference is saved.",
        signedOut: "Sign in as a manager to change your reminder preference.",
      },
      working: "Saving",
      failed: "The setting could not be saved. Try again in a moment.",
    },
    "expense-submitted": {
      title: "Expense submitted",
      heading: "Your expense was submitted",
      body: "It waits for a manager's decision.",
      viewExpense: "View expense",
      backToList: "Back to expenses",
      missing: "This expense does not exist.",
      failed: "The expense could not be loaded. Try again in a moment.",
      sections: {
        expense: {
          description: "Description",
          amount: "Amount",
          state: "State",
        },
      },
    },
  },
};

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
  threshold: {
    "https://claimwick.dev/problems/negative-threshold": "Enter a threshold of zero or more.",
    "spending.negative-threshold": "Enter a threshold of zero or more.",
  },
  reminder: {
    "https://claimwick.dev/problems/not-preference-owner": "Only the manager this preference belongs to, or finance, may change it.",
    "spending.not-preference-owner": "Only the manager this preference belongs to, or finance, may change it.",
  },
  export: {
    "https://claimwick.dev/problems/nothing-approved": "No approved expense awaits export, so there is no batch to send.",
    "spending.nothing-approved": "No approved expense awaits export, so there is no batch to send.",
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
