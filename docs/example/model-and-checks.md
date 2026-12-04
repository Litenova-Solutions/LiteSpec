# The Model and Its Checks

The project model joins a project's written records to its code, screens, and tests, and its checks report every gap as a finding. This page shows those checks on Claimwick with real output: the full run of `litespec model check` on the example, the waivers that cover its 27 findings, and the record and query commands an agent uses to load one record. Each command below ran against `examples/claimwick`, and the output is copied from that run.

## The Full Check

`litespec model check` builds the model in memory and reports each finding with its file, level, code, and message. Against the example it exits zero, because every finding is covered by a waiver. The full result, 27 findings, the backend reader line and the summary line, copied from the run, is:

```text
.litespec/behavior/modules/reporting/aggregates/reimbursed-expenses/aggregate.yaml:1 [covered S] [aggregate-unimplemented] Aggregate 'aggregate/reporting.reimbursed-expense' has no aggregate root carrying its mark.
.litespec/behavior/modules/reporting/aggregates/reimbursed-expenses/use-cases/erase-company-report-data/erase-company-report-data.yaml:1 [covered S] [repository-unimplemented] Aggregate 'aggregate/reporting.reimbursed-expense' changed by 'use-case/reporting.erase-company-report-data' has no Infrastructure repository implementing 'IReimbursedExpenseRepository'.
.litespec/behavior/modules/reporting/aggregates/reimbursed-expenses/use-cases/erase-company-report-data/erase-company-report-data.yaml:1 [covered S] [use-case-unimplemented] Use case 'use-case/reporting.erase-company-report-data' has no handler, reaction or job.
.litespec/behavior/modules/reporting/aggregates/reimbursed-expenses/use-cases/erase-company-report-data/erase-company-report-data.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/reporting.erase-company-report-data' has scenarios with no passing proof.
.litespec/behavior/modules/reporting/use-cases/list-reimbursed-expenses/list-reimbursed-expenses.yaml:1 [covered G] [use-case-flow-missing] Use case 'use-case/reporting.list-reimbursed-expenses' sits in no flow.
.litespec/behavior/modules/reporting/use-cases/list-reimbursed-expenses/list-reimbursed-expenses.yaml:1 [covered S] [use-case-unreached] Use case 'use-case/reporting.list-reimbursed-expenses' is reached through 'entry-point/claimwick-app', but no screen calls it.
.litespec/behavior/modules/reporting/use-cases/list-reimbursed-expenses/list-reimbursed-expenses.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/reporting.list-reimbursed-expenses' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/approve-expense/approve-expense.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.approve-expense' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/erase-company-data/erase-company-data.yaml:1 [covered S] [use-case-unimplemented] Use case 'use-case/spending.erase-company-data' has no handler, reaction or job.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/erase-company-data/erase-company-data.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.erase-company-data' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/erase-personal-data/erase-personal-data.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.erase-personal-data' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/export-expenses/export-expenses.yaml:1 [covered S] [use-case-unreached] Use case 'use-case/spending.export-expenses' is reached through 'entry-point/claimwick-app', but no screen calls it.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/export-expenses/export-expenses.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.export-expenses' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/list-expenses/list-expenses.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.list-expenses' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/read-expense/read-expense.yaml:1 [covered G] [use-case-flow-missing] Use case 'use-case/spending.read-expense' sits in no flow.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/read-expense/read-expense.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.read-expense' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/refuse-expense/refuse-expense.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.refuse-expense' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/reimburse-expense/reimburse-expense.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.reimburse-expense' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/expenses/use-cases/submit-expense/submit-expense.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.submit-expense' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/policies/use-cases/change-receipt-threshold/change-receipt-threshold.yaml:1 [covered S] [use-case-unreached] Use case 'use-case/spending.change-receipt-threshold' is reached through 'entry-point/claimwick-app', but no screen calls it.
.litespec/behavior/modules/spending/aggregates/policies/use-cases/change-receipt-threshold/change-receipt-threshold.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.change-receipt-threshold' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/receipts/use-cases/attach-receipt/attach-receipt.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.attach-receipt' has scenarios with no passing proof.
.litespec/behavior/modules/spending/aggregates/reminder-preferences/use-cases/change-reminder-preference/change-reminder-preference.yaml:1 [covered S] [use-case-unreached] Use case 'use-case/spending.change-reminder-preference' is reached through 'entry-point/claimwick-app', but no screen calls it.
.litespec/behavior/modules/spending/aggregates/reminder-preferences/use-cases/change-reminder-preference/change-reminder-preference.yaml:1 [covered S] [use-case-unverified] Use case 'use-case/spending.change-reminder-preference' has scenarios with no passing proof.
.litespec/intent/flows/export-approved-expenses/export-approved-expenses.yaml:1 [covered G] [step-screen-missing] Flow step 'step/export-approved-expenses.export-batch' is served by a browser or device use case but by no screen.
.litespec/intent/flows/set-receipt-threshold/set-receipt-threshold.yaml:1 [covered G] [step-screen-missing] Flow step 'step/set-receipt-threshold.set-threshold' is served by a browser or device use case but by no screen.
.litespec/intent/flows/submit-and-reimburse/submit-and-reimburse.yaml:1 [covered G] [step-screen-missing] Flow step 'step/submit-and-reimburse.set-reminder-preference' is served by a browser or device use case but by no screen.
Backend reader: syntax.
0 findings, 0 blocking, 27 covered.
```

The 27 covered findings fall into seven codes:

| Code | Count | Covered by |
|:---|:---|:---|
| `use-case-unverified` | 14 | `waiver/use-cases-unverified` |
| `use-case-unreached` | 4 | `waiver/expense-screens-unimplemented` |
| `step-screen-missing` | 3 | `waiver/expense-steps-unscreened` |
| `use-case-flow-missing` | 2 | `waiver/reimbursed-list-unserved` and `waiver/read-expense-unserved` |
| `use-case-unimplemented` | 2 | `waiver/erasure-example-not-implemented` |
| `repository-unimplemented` | 1 | `waiver/erasure-example-not-implemented` |
| `aggregate-unimplemented` | 1 | `waiver/erasure-example-not-implemented` |

Each code names one gap. The screen gap, the proof gap and the erasure gap are real: the web app holds three screens, no run records a passing proof for a scenario, and the account-closure process is recorded before the erasure commands it runs have code.

Every code in the table blocks when open. The link findings are level G on records and level S on code, and `use-case-unverified` (level S) blocks until a passing proof or a waiver covers it.

## A Waiver That Covers a Finding

Four use cases are reached through the web app, but the web app holds only three screens, so no screen calls them yet. The project accepts that gap as a waiver, a record that covers it until a date. Its file is `.litespec/governance/waivers/expense-screens-unimplemented/expense-screens-unimplemented.yaml`:

```yaml
type: waiver
id: waiver/expense-screens-unimplemented
title: Expense Screens Unimplemented
summary: The web app holds three screens, so four browser-reached use cases have no screen.
kind: gap
waives:
- use-case-unreached
appliesTo:
- use-case/reporting.list-reimbursed-expenses
- use-case/spending.change-receipt-threshold
- use-case/spending.change-reminder-preference
- use-case/spending.export-expenses
reason: The web app holds three screens, so four browser-reached use cases have no screen.
exitWhen: Four browser-reached use cases have no screen while the export, policy, preference, and reimbursed-list screens are unrecorded. The gap closes when each of them gains its screen.
expiresOn: 2027-06-01
closedBy:
- use-case/reporting.list-reimbursed-expenses
- use-case/spending.change-receipt-threshold
- use-case/spending.change-reminder-preference
- use-case/spending.export-expenses
```

The `waives` list names the finding code and the `appliesTo` list names the records the finding is about, so the finding is reported as covered and the run passes; [Waivers](../core/waivers.md) states what each field carries. After 2027-06-01 the waiver stops covering the finding, and the check fails again, which keeps unfinished work visible instead of letting it sit unnoticed.

The example holds seven waivers in `.litespec/governance/waivers/`. Six of them cover the codes in the table above, and the `export-review-bypass` waiver covers a provision rather than a finding.

## Proof for the Use Cases

The `use-case-unverified` findings say that a use case has scenarios with no passing proof. Submit expense shows why: tests confirm its two scenarios by naming them in `<proves>` tags, but no run has passed for them. [A Use Case in Code](a-use-case-in-code.md) shows the links. The waiver `waiver/use-cases-unverified` covers all fourteen use cases until the example ships a test run whose passing proofs cover every scenario.

## Querying One Record

`litespec model query` prints one record with its file, its line, and its links in both directions. Agents use it to load a record's context before they change it. Querying Submit expense returns its fields first, then its links and its computed state:

```text
dotnet run --project apps/cli/src/LiteSpec.Cli -- model query use-case/spending.submit-expense --root examples/claimwick
```

The `file` field names `.litespec/behavior/modules/spending/aggregates/expenses/use-cases/submit-expense/submit-expense.yaml`, and the `computed.completion.stage` field reads `coded`. The `implements` list names the three code files that carry the use case's mark, and the `proves` list names its two scenarios. The output is long, so [A Use Case in Code](a-use-case-in-code.md) shows only the computed part.

Two more forms find records without an identifier. `litespec model query --search "receipt threshold"` lists the records whose identifier, title, summary, or statement holds the text, with an exact identifier first. `litespec model query --list use-case --module spending` lists every use case of the spending module, one line per use case with identifier, title, and path. With `--search` or `--list`, no match prints nothing and exits 0.

## The Continuous Integration Jobs

The model check runs in the continuous integration jobs that [Continuous Integration](../quality/ci.md) describes. A pull request runs the jobs its changed areas select, so a change to a record or code file runs the model job.
