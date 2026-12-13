# Expense Decision

The expense decision screen is where a manager clears one submitted expense. The page shows one decision branch at a time: approval returns the manager to the expense record, and refusal records the refusal sentence beside the decision.

## Task

The manager clears one submitted expense by choosing one decision branch. The page frames one heading with the two decision branches. The approve branch runs use-case/spending.approve-expense and returns the manager to the expense record. The refuse branch takes the refusal reason, runs use-case/spending.refuse-expense, and shows the refusal sentence beside the branch.

## Branches

- Approve: The manager approves the submitted expense through `use-case/spending.approve-expense`.
- Refuse: The manager refuses the submitted expense through `use-case/spending.refuse-expense`.

Each branch renders on its own and holds one command. The screen offers the expense read that fills the page and both decision use cases.

## States

- loading: The expense facts show as placeholders while the expense loads.
- not-found: The page says the expense does not exist and links back to the expense record.
- refused: The refusal sentence appears beside the branch the manager chose.

## Example

Ben opens the decision for EXP-1042 from the expense record and approves the expense, so Cara can reimburse it on Friday.
