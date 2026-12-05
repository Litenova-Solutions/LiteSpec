# Expense Erasure

The expense erasure form is the page where finance erases the personal data of one decided expense after its retention ends. The business facts stay for the tax file, and the erasure cannot be undone.

## Task

Finance confirms the expense, then erases its personal data. The FormPage fills its command region with use-case/spending.erase-personal-data and returns to the expense record when finance cancels. The section names the expense the address supplies, so the form shows no inputs.

## States

- Working: The erase action shows it is working and takes no second press.
- Refused: The refusal sentence appears beside the erase action.
- Failed: The page offers to try again.

## Example

Cara opens the erasure form for the reimbursed fare, confirms its retention ended, and erases the personal data, so the tax file keeps only the business facts.
