# Expense Record

The expense record is the page where one expense is read and decided: its facts, its state, and the actions that state permits. Every decision and payout starts from what this page shows.

## Task

The reader checks the expense against its receipt, then acts depending on who they are and what the state permits. The RecordPage fills its query region with use-case/spending.read-expense, titles the page with the expense identifier, badges the state, and offers approval, attach, refusal and reimbursement as commands. The sections region groups the expense identifier with its state.

## States

- Loading: The expense facts show as placeholders while the expense loads.
- Missing: The page says the expense does not exist and links back to the list.
- Refused: The refusal sentence appears beside the action.

## Example

Ben opens EXP-1042, reads the submitted expense with its receipt, and approves it, so Cara can reimburse it on Friday.
