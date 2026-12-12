# Home

The home page is the first screen an employee reads when they open Claimwick. It orients them with the expenses that wait for a decision and the recent reimbursements, so the next step is one click away.

## Task

The employee reads the two queues, opens one expense from either queue, or starts a new expense. The page frames one heading, shows the waiting expenses first and the reimbursed expenses beneath them, and leads to the expense list for the full set. It reads the expenses through the same list query the expense list uses, filtered by state, so both screens agree on every row.

## States

- Loading: The queue rows show as placeholders while the expenses load.
- Empty: Each queue says it is empty, and the page points to the new expense form.
- Failed: The page says the expenses are unavailable and offers to try again.

## Example

Ava opens Claimwick on Monday. EXP-1042 is first in the waiting queue, submitted on 18 Nov 2026 for EUR 48.90, and the reimbursed queue shows EXP-1019 paid last week.
