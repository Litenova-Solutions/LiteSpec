# Intent Layer

The Intent layer lives under `.litespec/intent/` and records why the product exists, which problems it solves, who uses it, what requirements govern each capability, and which architectural decisions hold.

## Record Kinds in Intent

| Kind | Home Path | Purpose |
|:---|:---|:---|
| `product` | `.litespec/product.yaml` | Product name, summary, and brand voice. |
| `goal` | `.litespec/intent/goals/<name>.yaml` | Measurable business outcomes the product advances. |
| `problem` | `.litespec/intent/problems/<name>.yaml` | Concrete pain points features solve. |
| `constraint` | `.litespec/intent/constraints/<name>.yaml` | Regulatory, operational, or technical boundaries. |
| `actor` | `.litespec/intent/actors/<name>.yaml` | People or organizations interacting with the system. |
| `role` | `.litespec/intent/roles/<name>.yaml` | Named permission bundles granted to actors. |
| `feature` | `.litespec/intent/modules/<module>/features/<name>.yaml` | Cohesive user capability holding nested `requirement` entries. |
| `flow` | `.litespec/intent/flows/<name>.yaml` | Ordered user journeys linking steps to actors and outcomes. |
| `decision` | `.litespec/intent/decisions/<nnnn>-<name>.yaml` | Recorded architectural choice with options, choice, and `reopenedWhen` condition. |
| `direction` | `.litespec/intent/directions/<name>.yaml` | Product-wide design direction cited by modules and screens. |

## Writing Clean Intent Records

Keep every record literal, short, and verifiable. State concrete thresholds and observable behavior (for example, "Storefront calculates 21% VAT half-up in integer minor units and caps cumulative refunds at the order gross total" rather than vague goals).

Create new records with `litespec record new <type> <name>` so identifiers and paths follow the canonical schema immediately. Rename identifiers safely with `litespec record rename <old-id> <new-id>` so every incoming reference updates atomically.

## Upward Links and Checks

Every Behavior use case serves a flow step or fulfills a requirement declared in Intent. `litespec check` validates Intent records against `schemas/record.schema.yaml`, checks link targets (`link-broken`), verifies role and actor references, and checks prose clarity when invoked with `--review`.
