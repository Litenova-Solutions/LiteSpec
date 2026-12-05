# Company Closed

The company-closed event tells other modules that a company closed its account. A module holding the company data erases its own copy. The event carries only the company, so the consumer finds the company it must clear by that company.

## Example

Harbor and Pine closes its account. Spending publishes the company-closed event carrying the company, and the closure process erases the expense data of Harbor and Pine in spending and its report rows in reporting.
