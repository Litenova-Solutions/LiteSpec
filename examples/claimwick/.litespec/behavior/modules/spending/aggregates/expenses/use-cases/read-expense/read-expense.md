# Read Expense

Read Expense returns one expense with its current state to the reporting module. Reporting confirms each reimbursed expense still exists before it lists the payout, so finance never checks a payout against an expense Spending no longer holds.

## Flow

1. Reporting names one expense.
2. Spending returns the expense with its current state and its approval once a manager approves it.
3. Spending answers that no expense matches when the identity is unknown.

The answer carries the expense identity, the latest lifecycle state, and the approval group with the approval moment and the approver once the expense is approved. The query reads the expense as stored and changes nothing.

## Example

Cara, in finance, lists the reimbursed expenses of the week. Reporting reads Ava's 48.90 EUR train fare through this query and confirms the fare before it lists the payout to Cara.
