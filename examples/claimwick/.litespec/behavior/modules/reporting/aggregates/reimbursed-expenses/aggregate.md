# Reimbursed Expense

Reporting keeps one stored row for each reimbursed expense it lists for finance. The row stays while the company is active, and company erasure clears it.

## Lifecycle

A row arrives Kept when spending reimburses an expense. The row stays Kept while the company is active. Company erasure moves the row to Cleared through the erase-company-report-data command, and Cleared rows leave the finance list.

## Example

Ava takes the train to a client and finance reimburses the fare, so reporting keeps its row. Harbor and Pine closes its account, and the closure process clears the row with the reporting erase-company-report-data command.
