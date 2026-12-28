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
| `product` | `product/storefront` | `.litespec/product.yaml` |
| `goal` | `goal/accurate-order-totals` | `.litespec/intent/goals/accurate-order-totals.yaml` |
| `feature` | `feature/ordering.orders` | `.litespec/intent/modules/ordering/features/orders.yaml` |
| `requirement` | `requirement/orders.half-up-vat` | Nested under owning `feature` |
| `decision` | `decision/0001-use-litepersist` | `.litespec/intent/decisions/0001-use-litepersist.yaml` |
| `module` | `module/ordering` | `.litespec/behavior/modules/ordering/module.yaml` |
| `aggregate` | `aggregate/ordering.order` | `.litespec/behavior/modules/ordering/aggregates/orders/aggregate.yaml` |
| `use-case` | `use-case/ordering.refund-order` | `.litespec/behavior/modules/ordering/aggregates/orders/use-cases/ordering.refund-order/ordering.refund-order.yaml` |
| `result` | `result/ordering.refund-order.order-refund-exceeds-total` | Nested under owning `use-case` |
| `scenario` | `scenario/ordering.refund-order.rejects-over-refund` | Nested under owning `use-case` |
| `permission` | `permission/ordering.refund-order` | `.litespec/behavior/modules/ordering/permissions.yaml` |
| `screen` | `screen/storefront-web.orders` | `.litespec/behavior/entry-points/storefront-web/screens/storefront-web.orders/storefront-web.orders.yaml` |
| `waiver` | `waiver/ordering-legacy-import` | `.litespec/governance/waivers/ordering-legacy-import/ordering-legacy-import.yaml` |

## Waivers

A waiver record in `.litespec/governance/waivers/` names the exact finding codes or rule IDs in `waives`, the covered `appliesTo` record IDs or `paths` globs, a plain `reason`, `consequences`, and an `expiresOn` date (`YYYY-MM-DD`) when temporary. Expired waivers fail `litespec check --release`.
