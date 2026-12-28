# Record Formats Reference

LiteSpec records are YAML mappings under `.litespec/` validated against `schemas/record.schema.yaml` and `schemas/glossary.schema.yaml`.

## Formatting Rules

Run `litespec sync --kind format` to format every record deterministically:

- Wrap prose strings at 88 columns using folded block scalars (`>-`).
- Separate top-level sections and multi-key list items with blank lines.
- Use plain keyboard ASCII prose in the present tense with Title Case titles.

## Canonical Identifier Grammar

Identifiers take the form `<kind>/<name>`, `<kind>/<module>.<name>`, or `<kind>/<parent>.<name>`:

| Kind | Example ID | File Location |
|:---|:---|:---|
| `product` | `product/claimwick` | `.litespec/product.yaml` |
| `goal` | `goal/timely-reimbursement` | `.litespec/intent/goals/timely-reimbursement.yaml` |
| `feature` | `feature/spending.expense-claims` | `.litespec/intent/modules/spending/features/expense-claims.yaml` |
| `requirement` | `requirement/expense-claims.receipt-above-25-eur` | Nested under owning `feature` |
| `decision` | `decision/0001-use-litepersist` | `.litespec/intent/decisions/0001-use-litepersist.yaml` |
| `module` | `module/spending` | `.litespec/behavior/modules/spending/module.yaml` |
| `aggregate` | `aggregate/spending.expense-claim` | `.litespec/behavior/modules/spending/expense-claims/aggregate.yaml` |
| `use-case` | `use-case/spending.submit-expense-claim` | `.litespec/behavior/modules/spending/expense-claims/submit-expense-claim.yaml` |
| `result` | `result/submit-expense-claim.receipt-missing` | Nested under owning `use-case` |
| `scenario` | `scenario/submit-expense-claim.rejects-missing-receipt` | Nested under owning `use-case` |
| `permission` | `permission/spending.submit-claim` | `.litespec/behavior/modules/spending/permissions.yaml` |
| `screen` | `screen/web.expense-claims-list` | `.litespec/behavior/entry-points/web/screens/expense-claims-list.yaml` |
| `waiver` | `waiver/spending-legacy-import` | `.litespec/governance/waivers/spending-legacy-import.yaml` |

## Waivers

A waiver record in `.litespec/governance/waivers/` names the exact finding codes or rule IDs in `waives`, the covered `appliesTo` record IDs or `paths` globs, a plain `reason`, `consequences`, and an `expiresOn` date (`YYYY-MM-DD`) when temporary. Expired waivers fail `litespec check --release`.
