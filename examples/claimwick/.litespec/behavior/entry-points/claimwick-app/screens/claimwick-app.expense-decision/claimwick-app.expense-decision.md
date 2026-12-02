# Expense Decision

The expense decision screen is where a manager clears one submitted expense. The page keeps the expense facts in a pinned summary and shows one decision branch at a time.

## Task

The manager clears one submitted expense by choosing one decision branch.

```wireframe
page
  header
    heading "Decide EXP-1042"
    text "Submitted by Ava for the client visit."
    text "Receipt attached."
  tabs
    tab "Approve" -> spending.approve-expense
    tab "Refuse" -> spending.refuse-expense
  region "Decision"
    action primary "Confirm approval" -> spending.approve-expense
    action "Confirm refusal" -> spending.refuse-expense
  link "Back to the expense record"
```

The approve branch confirms the expense and returns the manager to the expense record. The refuse branch records the refusal sentence beside the decision. Both branches use the same expense facts, so the manager never opens a second page to decide.

## Modes

- Approve: The manager approves the submitted expense through `use-case/spending.approve-expense`.
- Refuse: The manager refuses the submitted expense through `use-case/spending.refuse-expense`.

Each mode renders on its own and holds one command. The screen offers both use cases, and the locked WorkPage page type shows one branch at a time. Decision `decision/0006-focused-expense-decision` states why this choice is a WorkPage rather than a second RecordPage.

## States

- Loading: The expense facts show as placeholders while the expense loads.
- Missing: The page says the expense does not exist and links back to the expense record.
- Refused: The refusal sentence appears beside the branch the manager chose.

## Example

Ben opens the decision for EXP-1042, reads the client visit and the attached receipt, then approves the expense so Cara can reimburse it on Friday.
