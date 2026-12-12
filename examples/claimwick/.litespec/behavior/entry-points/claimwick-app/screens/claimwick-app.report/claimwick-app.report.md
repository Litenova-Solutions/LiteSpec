# Reimbursement Report

The reimbursements report is the page where finance reads every reimbursed expense with the employee it was paid to, and exports the approved expenses for the payout batch. It is the one place finance checks what has been paid out.

## Task

Finance reads the rows, one per reimbursed expense, newest first, with the employee, the amount with its currency and the time of payment. A row opens its expense record. The export action writes the approved expenses of the period to one file. When no approved expense awaits the export, the refusal sentence appears beside the action and no file is written. The page has no period filter, because the report lists every reimbursed expense the company holds.

## States

- Loading: The rows show as placeholders while the report loads.
- Empty: The report says no expense is reimbursed yet.
- Failed: The report says it is unavailable and offers to try again.
- Refused: The refusal sentence appears beside the export action.

## Example

Cara opens the report on Friday before the payout run. EXP-1042 is first, paid to Ava on 20 Nov 2026 for EUR 48.90, and the export action writes the approved expenses of the week to one file.
