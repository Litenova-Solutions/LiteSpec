# Erase Company Report Data

The closure process clears every reimbursed-expense row of one closed company. The command runs once per company and clears the rows reporting lists for finance.

## Flow

The closure process names one closed company. Reporting clears every reimbursed-expense row of the company. A second run finds no rows to clear.

## Example

Harbor and Pine closes its account with listed reimbursements. The closure process clears the report rows of Harbor and Pine with `use-case/reporting.erase-company-report-data`.
