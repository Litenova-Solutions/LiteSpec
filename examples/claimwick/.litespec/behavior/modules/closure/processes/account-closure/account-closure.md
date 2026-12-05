# Account Closure

When a company closes its account, the closure process erases the company data in spending and in reporting. Spending erases first and reporting follows, and the process completes only after both report done.

## Trigger

The company-closed event of spending starts one instance, and the company field of that event keys it.

## Participants

Spending erases the expense data of the company, and reporting clears the report rows of the company.

## Steps

The process runs the spending erase-company-data command and then the reporting erase-company-report-data command, which waits for the spending step. It completes with the reporting command, whose idempotency makes the repeat a confirmation that nothing is left to clear.

## Erasure

This process is the tenant-erasure process: it erases tenant scope, and every module that erases tenant data takes part in it.

## Example

Harbor and Pine closes its account with decided expenses past their retention. The closure process erases the spending expense data and clears the reporting report rows, and completes after both report done.
