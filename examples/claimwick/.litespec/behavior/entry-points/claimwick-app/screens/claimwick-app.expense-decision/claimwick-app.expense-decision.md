# Expense Decision

The expense decision screen is where a manager clears one submitted expense. The page shows one decision branch at a time: approval returns the manager to the expense record, and refusal records the refusal sentence beside the decision.

## Task

The manager clears one submitted expense by choosing one decision branch. The WorkPage fills its query region with use-case/spending.read-expense and its decision region with the approve and refuse branches. The approve branch runs use-case/spending.approve-expense and returns the manager to the expense record. The refuse branch takes the refusal reason, runs use-case/spending.refuse-expense, and shows the refusal sentence beside the branch.

## Branches

- Approve: The manager approves the submitted expense through `use-case/spending.approve-expense`.
- Refuse: The manager refuses the submitted expense through `use-case/spending.refuse-expense`.

Each branch renders on its own and holds one command. The screen offers the expense read that fills the page and both decision use cases, and the WorkPage page type shows one branch at a time. The `why` field of the record states why no standard page type fits.

## States

- Loading: The expense facts show as placeholders while the expense loads.
- Missing: The page says the expense does not exist and links back to the expense record.
- Refused: The refusal sentence appears beside the branch the manager chose.

## Example

Ben opens the decision for EXP-1042 from the expense record and approves the expense, so Cara can reimburse it on Friday.
