# Closure

Closure drives the account-closure process across spending and reporting. It owns the sequence and no participant data: spending erases its expenses and reporting clears its rows, each in its own command and its own transaction.

## Coverage

Closure runs the account-closure process, which erases one company data in spending and in reporting. Closure depends on spending and reporting and holds no Contracts.

## Boundaries

Closure changes no expense or report row itself and publishes no facts. Each participant erases its own aggregates in its own command, and spending and reporting send nothing to closure.

## Example

Harbor and Pine closes its account. The closure module runs the account-closure process, which runs the spending erase-company-data command and the reporting erase-company-report-data command, each in its own transaction.
