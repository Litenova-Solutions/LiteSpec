# Expense List

The expense list is the page where an employee watches their own expenses, newest first, with the amount and the latest state of each. The employee plans around the money and needs to see what each expense waits for without asking.

## Task

The employee scans the list for one expense, opens it to read or act on it, or starts a new one. The page frames one heading with the expense table, filters rows through the state tabs, opens the expense record from the first column, and points to the new expense form when the employee holds no expenses yet.

## States

- first-use: The list says it is empty and points to the new expense form. With no expenses yet, the employee follows its pointer to the new expense form.
- no-results: The toolbar stays, and the list says no expense matches the state filter and offers to clear it.
- loading: The rows show as placeholders while the list loads.
- error: The page says the list is unavailable and offers to try again.

No refusal appears here, because listing takes no input the product can refuse.

## Example

Ava opens the list after her client visit. EXP-1042 sits at the top, submitted on 18 Nov 2026 for EUR 48.90 and waiting for Ben.
