// The English dictionary of the Claimwick web frontend. Every sentence the
// console shows lives here, one file per locale, so each copy call site reads
// the same fill and fallback from one home.
import { z } from "zod";

// The leave guard of the expense forms: the words a form asks before it is left with entries in it.
const formLeave = {
  title: "Leave without finishing?",
  description: "The entries on this page are not saved, and they are lost when you leave.",
  stay: "Stay on the page",
  leave: "Leave the page",
};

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
        expenseId: "Expense",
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
      count: { one: "expense", other: "expenses" },
      zone: "Times in",
      states: {
        "first-use": {
          title: "No expenses yet",
          description: "Start a new expense to submit your first receipt.",
        },
        "no-results": {
          title: "No expenses match",
          description: "Clear the state filter to see every expense.",
        },
        error: {
          title: "Expenses not loaded",
          description: "The expenses could not be loaded. Try again in a moment.",
        },
      },
      failed: "The expenses could not be loaded. Try again in a moment.",
    },
    "expense-record": {
      title: "Expense",
      missing: "This expense does not exist.",
      failed: "The expense could not be loaded. Try again in a moment.",
      backToList: "Back to expenses",
      retry: "Try again",
      factsLabel: "Expense facts",
      activityLabel: "Activity",
      listLabel: "Expenses",
      openFullPage: "Open full page",
      emptyDetail: "Select an expense to see its details.",
      errorTitle: "Expense not loaded",
      notDone: "The change was not made.",
      facts: {
        expenseId: "Expense",
        description: "Description",
        state: "State",
        amount: "Amount",
        submittedAt: "Submitted",
      },
      commands: {
        approveExpense: "Approve",
        refuseExpense: "Refuse",
        attachReceipt: "Attach receipt",
        reimburseExpense: "Reimburse",
      },
    },
    "new-expense": {
      title: "New expense",
      back: "Back to expenses",
      fields: {
        description: { label: "Description" },
        amount: { label: "Amount" },
        currency: { label: "Currency" },
        receipt: { label: "Receipt", hint: "Expenses above EUR 25.00 need a receipt." },
      },
      submit: "Submit expense",
      submitting: "Submitting expense",
      required: (label: string) => `${label} is required`,
      invalid: (label: string) => `${label} is not in the right form`,
      errorSummaryTitle: "There is a problem with this expense",
      leave: formLeave,
      states: {
        error: {
          title: "The expense could not be submitted.",
          description: "Every entry is still here. Submit the expense again.",
        },
      },
      failed: "The expense could not be submitted. Try again.",
    },
    "expense-erasure": {
      title: "Erase personal data",
      back: "Back to the expense",
      description:
        "Erasure removes the personal data of this expense once its retention ends. The expense facts stay for the audit trail.",
      fields: {
        expense: { label: "Expense" },
      },
      submit: "Erase personal data",
      submitting: "Erasing personal data",
      required: (label: string) => `${label} is required`,
      invalid: (label: string) => `${label} is not in the right form`,
      leave: formLeave,
      states: {
        error: { title: "The personal data could not be erased.", description: "Try again in a moment." },
      },
      dialog: {
        title: "Erase personal data",
        description: "This removes the personal data now. This cannot be undone.",
        confirm: "Erase personal data",
        cancel: "Cancel",
      },
      failed: "The personal data could not be erased. Try again in a moment.",
    },
    "expense-decision": {
      title: "Expense decision",
      back: "Back to the expense record",
      factsLabel: "Expense facts",
      decisionLabel: "Decision",
      facts: {
        expenseId: "Expense ID",
        description: "Description",
        state: "State",
        amount: "Amount",
        submittedAt: "Submitted",
      },
      choices: {
        state: {
          Submitted: "Submitted",
          Approved: "Approved",
          Refused: "Refused",
          Reimbursed: "Reimbursed",
          Erased: "Erased",
        },
      },
      fields: {
        expense: { label: "Expense" },
        reason: { label: "Reason" },
      },
      decisions: {
        "use-case/spending.approve-expense": {
          label: "Approve",
          sentence: "Approving sends the expense on for reimbursement.",
        },
        "use-case/spending.refuse-expense": {
          label: "Refuse",
          sentence: "Refusing returns the expense to the employee with the reason you give.",
        },
      },
      submitting: "Sending the decision",
      errorSummaryTitle: "There is a problem with this decision",
      required: (label: string) => `${label} is required`,
      invalid: (label: string) => `${label} is not valid`,
      leave: {
        title: "Leave without deciding?",
        description: "The reason you typed is not saved, and it is lost when you leave.",
        stay: "Stay on the page",
        leave: "Leave the page",
      },
      states: {
        "not-found": { title: "This expense does not exist." },
        error: { title: "The expense could not be loaded.", description: "Try again in a moment." },
      },
      retry: "Try again",
      refused: "The expense was refused.",
      approveFailed: "The expense could not be approved. Try again in a moment.",
      refuseFailed: "The expense could not be refused. Try again in a moment.",
    },
    home: {
      title: "Home",
      description: "What waits for a decision, and what was recently paid out.",
      primary: "New expense",
      links: {
        reports: "Reimbursements",
        settings: "Settings",
      },
      attention: "Items needing attention",
      queue: "Your queue",
      retry: "Try again",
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
      states: {
        empty: {
          title: "Nothing needs you yet",
          description: "Start a new expense to submit your first receipt.",
        },
        error: {
          title: "The home page could not be loaded",
          description: "The expenses could not be loaded. Try again in a moment.",
        },
      },
      failed: "The expenses could not be loaded. Try again in a moment.",
    },
    report: {
      title: "Reimbursement Report",
      description: "Every reimbursed expense, newest first, with the employee it was paid to.",
      resultsTitle: "Reimbursed expenses",
      columns: {
        expenseId: "Expense ID",
        employeeId: "Employee",
        amount: "Amount",
        currency: "Currency",
        reimbursedAt: "Paid on",
      },
      apply: "Apply",
      totals: "Total",
      applied: "Every reimbursed expense",
      zone: "Times are in the time zone {zone}.",
      export: "Export approved expenses",
      exporting: "Exporting",
      retry: "Try again",
      states: {
        empty: { title: "No expense is reimbursed yet." },
        error: { title: "The report is not available.", description: "Try again in a moment." },
      },
      exportFailed: "The approved expenses could not be exported. Try again in a moment.",
    },
    settings: {
      title: "Settings",
      description: "The receipt threshold for the company and your approval reminders.",
      railLabel: "Settings sections",
      sections: {
        "use-case/spending.change-receipt-threshold": {
          title: "Receipt threshold",
          description: "An expense above this amount needs its receipt attached.",
          save: "Save threshold",
          saving: "Saving",
          saved: "The receipt threshold is saved.",
          applying: "Saving",
        },
        "use-case/spending.change-reminder-preference": {
          title: "Approval reminders",
          save: "Save preference",
          saving: "Saving",
          saved: "Your reminder preference is saved.",
          applying: "Saving",
        },
      },
      fields: {
        threshold: { label: "Threshold" },
        receivesReminders: { label: "Send me a reminder for a waiting expense" },
        reason: { label: "Reason" },
      },
      moneyParts: { amount: "Amount", currency: "Currency" },
      required: (label: string) => `Enter ${label.toLowerCase()}`,
      invalid: (label: string) => `${label} is not valid`,
      leave: {
        title: "Leave without saving?",
        description: "Changes you have not saved are lost when you leave.",
        stay: "Stay on the page",
        leave: "Leave the page",
      },
      states: {
        error: { title: "The setting could not be saved.", description: "Try again in a moment." },
      },
      thresholdInvalid: "Enter the amount as digits with at most two decimals.",
      signedOut: "Sign in as a manager to change your reminder preference.",
      failed: "The setting could not be saved. Try again in a moment.",
    },
    "expense-submitted": {
      title: "Your expense was submitted",
      documentTitle: "Expense submitted",
      description: "It waits for a manager's decision.",
      tones: { success: "Submitted", info: "Information", warning: "Not found", danger: "Failed" },
      facts: "Expense facts",
      states: {
        "not-found": { title: "This expense does not exist." },
        error: { title: "The expense could not be loaded.", description: "Try again in a moment." },
      },
      viewExpense: "View expense",
      backToList: "Back to expenses",
      retry: "Try again",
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
