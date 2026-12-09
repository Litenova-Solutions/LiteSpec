# Erase Company Data

Finance erases the personal data of every decided expense of one closed company. The command runs once per company and orders the company aggregates itself instead of chaining one reaction per aggregate.

## Flow

Finance names one closed company. Spending refuses the erasure with `spending.retention-not-ended` when retention stands, and with `spending.tax-audit-hold` while the tax office audits the year. Spending pseudonymizes every decided expense of the company and raises the erased event for each erased expense. A second run finds nothing to erase.

## Example

Harbor and Pine closes its account after its retention ended. Cara erases the personal data of the company with `use-case/spending.erase-company-data`. Every decided expense of Harbor and Pine moves to Erased.
