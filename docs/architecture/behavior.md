# Behavior Layer

The Behavior layer lives under `.litespec/behavior/` and defines the exact functional contract of every module, aggregate, use case, reaction, scheduled job, permission, refusal, and screen.

## Module Folder Layout

Each bounded context owns one folder under `.litespec/behavior/modules/<module>/`:

```text
.litespec/behavior/modules/ordering/
  module.yaml
  permissions.yaml
  aggregates/
    orders/
      aggregate.yaml
      refusals.yaml
      rules/
        order.vat-and-total-calculation/
          order.vat-and-total-calculation.yaml
        order.refund-never-exceeds-total/
          order.refund-never-exceeds-total.yaml
      use-cases/
        ordering.place-order/
          ordering.place-order.yaml
        ordering.confirm-order/
          ordering.confirm-order.yaml
        ordering.refund-order/
          ordering.refund-order.yaml
        ordering.list-orders/
          ordering.list-orders.yaml
  reactions/
    notify-fulfillment-on-order-confirmed.yaml
  jobs/
    expire-abandoned-draft-orders.yaml
  settings/
    ordering-settings.yaml
```

## Core Behavior Contracts

- **Module (`module.yaml`):** Declares module name, boundary summary, and owned aggregates.
- **Permissions (`permissions.yaml`):** Declares the closed list of `permission/<module>.<action>` entries and which roles hold each permission. The source generator checks collisions (`LS5009`) and undeclared roles (`LS5012`), and `litespec sync` generates strongly typed permission constants.
- **Aggregate (`<plural>/aggregate.yaml`):** Declares the transaction boundary, lifecycle states, invariants, and domain events.
- **Rule (`<plural>/rules/<rule>/<rule>.yaml`):** Declares a verifiable business law (`calculation`, `invariant`, `atomicity`, `reservation`) governing an aggregate or use case. Calculation rules are proved directly by Z3 `[Theorem]` and PCG64 `[Property]` suites rather than hand-maintained YAML `examples:` tables; stateful aggregate invariants are proved by `[Property]` or `StateMachine<TState>` `[Simulation]` suites; atomicity and reservation rules are proved by `IsolationMode.ClonedDatabase` + `Verify.RaceAsync` races.
- **Use Case (`<plural>/<use-case>.yaml`):** Declares `kind` (`command` or `query`), `access` (`grant`, `permission`, `tenant`), structured `results` (success and named `refusal` outcomes), and concrete `scenarios` focused on observable boundary journeys, refusal wire contracts, `competesWith` concurrency races, and outbox failure modes.
- **Entry Points and Screens (`.litespec/behavior/entry-points/<app>/`):** Declare web, API, CLI, or MCP surfaces and screen contracts mapping each route to an archetype, queries, commands, and required permissions.

## Deterministic Code Generation Boundary

LiteSpec generates only deterministic constant tables and typed identifiers from Behavior records via `litespec sync`:

1. Module refusal code constants (`*RefusalCodes.generated.cs`)
2. Module permission constants (`*Permissions.generated.cs`)
3. Strongly typed `readonly record struct` aggregate identifiers (`*Id.generated.cs`)

Domain logic, Application handlers, LitePersist maps, and Minimal API endpoints remain hand-authored C# validated continuously by `LiteSpec.Analyzers` and `litespec check`.
