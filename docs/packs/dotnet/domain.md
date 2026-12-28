# .NET Domain Layer

**Stack:** dotnet
**Concern:** domain

This page states how the Domain layer of a .NET 11 backend is structured in C#. It is for developers who write aggregates, value objects, polymorphic unions, domain events, and refusal exceptions under `Domain/`. Domain code stays pure, deterministic, provider-agnostic, and free of framework or transport concerns.

## Concepts

### Concept-First Aggregate Folders

Each aggregate lives in its own plural folder under `Domain/{Aggregates}/` using a concept-first layout:

```text
Domain/
  BillingPeriod.cs                    module-shared value object (used by 2+ aggregates)
  Vat/                                module-shared concept family
  Exceptions/                         module-shared DomainException types
  Expenses/
    Expense.cs                        aggregate root
    IExpenseRepository.cs             aggregate repository interface
    ExpenseNumber.cs                  aggregate-owned value object beside root
    ExpenseState.cs                   polymorphic abstract record hierarchy (when lifecycle exists)
    Lines/                            multi-type concept family (base + sealed variants)
    Events/                           immutable IDomainEvent types
    Exceptions/                       aggregate-scoped DomainException types
```

Retired technical-bucket folders (`ValueObjects/`, `Values/`, `Entities/`) are forbidden (`LS2103`). Singular value objects owned by one aggregate sit directly in `Domain/{Aggregates}/`; multi-type concept families sit in a named concept subfolder (`Lines/`, `Vat/`); module-shared value objects and exceptions sit in `Domain/` and `Domain/Exceptions/`.

### Encapsulation, Value Objects, and Polymorphic Unions

Aggregate roots derive from `AggregateRoot<TId>`, expose private constructors with named static `Create(...)` factories, and protect every invariant internally (`LS1015`, `LS3006`). Value objects are `sealed record` types implementing `IValueObject` with private constructors and validating static `Create(...)` factories so no invalid instance can be constructed.

Closed sets and discriminated data shapes are modeled as `abstract record` hierarchies with `sealed record` variants instead of C# `enum` types (`LS1002`). Scalar closed sets expose `Code` and `FromCode`/`TryFromCode` (`LS1025`). Domain types carry multi-line XML `<summary>` documentation (`LS1011`) and never embed payment or infrastructure vendor names (`LS2105`).

## Standards

### Keep Domain Free of Outer-Layer Concerns

**ID:** `litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST reference only the .NET base class library, Kernel types, Contracts identifiers and refusal codes, rulebook models, and same-module Domain types, with zero payment or infrastructure vendor names.

**Rationale:** Business rules stay deterministic, testable, and independent of storage, transport, or external payment processors when Domain references no outer layers or vendor SDKs. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `Expense` references `Money`, `ExpenseId`, and `SpendingRefusalCodes`, while LitePersist maps and vendor webhooks live in `Infrastructure/` and `WebApi/`.

**Checked by:** `dotnet build` reports `LS1001` for outer-layer or disallowed namespace references in Domain and `LS2105` for vendor names in Domain or Application.

### Construct Aggregate Parts Only Inside the Root

**ID:** `litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** Code outside an aggregate's `Domain/` folder MUST NOT construct the aggregate's child entities or mutable internal types directly; outer layers may construct immutable `IValueObject` types, typed identifiers, root factory inputs, and `DomainException` refusals.

**Rationale:** The root factories and business methods guard aggregate invariants, while immutable value objects and typed identifiers validate inputs cleanly at the Application boundary. This provision binds `litespec/core/backend-domain#reach-an-aggregate-only-through-its-root` for .NET.

**Example:** Application handlers build immutable `ExpenseNumber` value objects and pass them into `Expense.Create(...)` rather than instantiating child entities directly.

**Checked by:** `dotnet build` reports `LS1014` for outer layers constructing non-value aggregate internals.

### Model Child Entities as Sealed Classes

**ID:** `litespec/packs/dotnet/domain#model-child-entities-as-sealed-classes`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** Child entities deriving from `Entity<TId>` and value objects implementing `IValueObject` MUST stay sealed with private or internal constructors and no public setters, behind validating static factory methods.

**Rationale:** Private constructors and read-only properties ensure every entity and value object enters the system valid and changes only through enforcing domain methods. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `ExpenseLine` exposes a private or internal constructor used only by `Expense`, and `ExpenseNumber` exposes a private constructor behind `ExpenseNumber.Create(string)`.

**Checked by:** `dotnet build` reports `LS1015` for public constructors, public setters, or mutable collections on aggregate roots, entities, or value objects.

### Keep Static Helper Classes Out of Domain

**ID:** `litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST NOT declare procedural static helper classes whose members are all static unless every member is an extension method.

**Rationale:** Procedural static bags hide cohesive concepts that belong on value objects, aggregate policies, or stateless `Domain/Services/` collaborators. This provision binds `litespec/core/backend-domain#use-stateless-domain-services-for-ownerless-rules` for .NET.

**Example:** Tax calculations belong in a cohesive `VatCalculation` value object or policy type rather than a `static class VatHelpers`.

**Checked by:** `dotnet build` reports `LS1018` for procedural static helper classes in Domain.

### Keep Asynchronous Reads Out of Domain

**ID:** `litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST declare asynchronous members only on repository interfaces (`I*Repository`).

**Rationale:** Domain logic stays pure and synchronous: handlers load aggregates and read clocks or external data in Application before calling synchronous Domain methods. This provision binds `litespec/core/backend-domain#pass-nondeterministic-values-into-domain` for .NET.

**Example:** `Expense.Approve(ApproverId approverId, DateTimeOffset decidedAt)` is synchronous, while `IExpenseRepository.GetByIdAsync` performs async I/O.

**Checked by:** `dotnet build` reports `LS1019` for async or Task-returning Domain members outside repository interfaces, and `LS1009` for clock or random reads in Domain.

### Model Every Aggregate Lifecycle with State Records

**ID:** `litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records`

**Strength:** required

**Applies to:** artifact: state-record

**Statement:** Every aggregate with a lifecycle MUST expose its state through an `IDomainState` abstract record hierarchy with sealed state cases, while stateless ledger aggregates may omit a `State` property.

**Rationale:** Discriminated state records carry state-specific fields directly on the state that owns them, eliminating parallel nullable columns on the root. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `ExpenseState` defines `ExpenseDraftState`, `ExpenseSubmittedState`, and `ExpenseApprovedState`, while a stateless `MonthlyUsage` counter aggregate omits `State`.

**Checked by:** `dotnet build` reports `LS1003` for a lifecycle aggregate missing a valid `State` hierarchy, `LS1004` for an unsealed state case, and `LS1013` for a non-exhaustive switch over sealed cases; `litespec check` reports `aggregate-state-drift`.

### Model Every Closed Set of Domain Values Without Enums

**ID:** `litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums`

**Strength:** required

**Applies to:** artifact: value-object

**Statement:** Domain code MUST model closed sets and variant payloads as `abstract record` hierarchies with `sealed record` cases rather than C# `enum` declarations, with scalar closed sets exposing `Code` and `FromCode` or `TryFromCode`.

**Rationale:** Enums cannot hold variant-specific data and admit undefined cast values. Polymorphic record hierarchies carry per-variant payloads cleanly and persist directly in LitePersist. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `InvoiceLine` is an `abstract record` with sealed variants carrying distinct fields per line kind, while scalar `SubscriptionInterval` exposes `Code` and `FromCode`.

**Checked by:** `dotnet build` reports `LS1002` for an enum in Domain, `LS1013` for non-exhaustive switches, and `LS1025` for a scalar payload-free closed set missing `Code` or `FromCode`/`TryFromCode`.

### Use Strongly Typed Version 7 Identifiers

**ID:** `litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** Every aggregate identifier MUST be a `readonly record struct` wrapping a non-empty `Guid`, implementing `ITypedId` and `IParsable<TId>`, refusing `Guid.Empty`, and declaring no implicit conversion.

**Rationale:** Strongly typed identifiers prevent cross-aggregate ID mix-ups at compile time and bind cleanly across Minimal API routes, LiteBus contracts, and LitePersist maps. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `ExpenseId` lives in `Claimwick.Spending.Contracts/Expenses/ExpenseId.cs` (or in `Domain/Expenses/` when internal-only) and exposes `New()`, `From(Guid)`, `Parse`, and `TryParse`.

**Checked by:** `dotnet build` reports `LS1012` for malformed identifier structs or raw `Guid` aggregate identities and `LS1011` for missing XML doc comments.

### Reference Other Aggregates by Typed Identifier

**ID:** `litespec/packs/dotnet/domain#reference-other-aggregates-by-typed-identifier`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** An aggregate MUST reference another aggregate only by its strongly typed identifier, never by holding a reference to another aggregate root or entity.

**Rationale:** Referencing by typed identifier preserves independent consistency boundaries and prevents accidental cross-aggregate graph loading. This provision binds `litespec/core/backend-domain#reference-other-aggregates-by-id` for .NET.

**Example:** `Expense` stores `EmployeeId` rather than an `Employee` object reference.

**Checked by:** `dotnet build` reports `LS1016` for an aggregate property typed as another aggregate root or entity.

### Keep Repository Interfaces in Domain

**ID:** `litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain`

**Strength:** required

**Applies to:** artifact: repository

**Statement:** Each aggregate repository interface MUST live beside its root in `Domain/{Aggregates}/I{Root}Repository.cs` and expose only aggregate load, find, stage, and remove verbs without `IQueryable` or store sessions.

**Rationale:** Narrow aggregate repositories keep persistence abstractions aligned with aggregate consistency boundaries while hiding query engines and database sessions in Infrastructure. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `IExpenseRepository` defines `GetByIdAsync`, `FindByIdAsync`, `Store`, and `Remove` without returning `IQueryable<Expense>`.

**Checked by:** `dotnet build` reports `LS1010` for a repository interface exposing query surfaces or store sessions.

### Raise Immutable Domain Facts

**ID:** `litespec/packs/dotnet/domain#raise-immutable-domain-facts`

**Strength:** required

**Applies to:** artifact: domain-event

**Statement:** Every domain event MUST be an internal immutable `sealed class` or `sealed record` in `Domain/{Aggregates}/Events/{Root}{Fact}DomainEvent.cs` implementing `IDomainEvent` with `init`-only properties or explicit constructor initialization and no mutable members.

**Rationale:** Immutable domain facts carry the exact identifiers and values reactions need after commit without leaking mutable aggregate state. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `ExpenseApprovedDomainEvent` in `Domain/Expenses/Events/` declares `required` `{ get; init; }` properties for `ExpenseId`, `ApproverId`, `Amount`, and `DecidedAt`.

**Checked by:** `dotnet build` reports `LS1007` for mutable or non-sealed domain events.

### Reject Business Violations with Domain Exceptions

**ID:** `litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** Business rule violations MUST throw a top-level `sealed class` subclass of `DomainException` named `*DomainException` carrying its stable refusal `Code`, placed in `Domain/{Aggregates}/Exceptions/` or module-shared `Domain/Exceptions/`.

**Rationale:** Dedicated domain exception types bind every invariant refusal to a stable contract code mapped once at the HTTP/LiteBus boundary without generic exception throws or inline nested exceptions. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** `ExpenseReceiptMissingDomainException` lives in `Domain/Expenses/Exceptions/` and returns `SpendingRefusalCodes.ReceiptMissing` from `Code`.

**Checked by:** `dotnet build` reports `LS1005` for throwing non-domain exceptions in Domain, `LS1006` for malformed or misplaced `DomainException` subclasses, and `LS1024` for Domain exceptions not ending in `DomainException`.

### Throw Only Refusal Codes the Module Owns

**ID:** `litespec/packs/dotnet/domain#throw-only-refusal-codes-the-module-owns`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** Each refusal code declared by a module MUST be owned by that module and carried by at most one domain exception type per rule.

**Rationale:** Clear ownership keeps blame, HTTP ProblemDetails mapping, and cross-module error contracts unambiguous. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** Only `Claimwick.Spending` throws refusal codes prefixed with `spending.`.

**Checked by:** `litespec check` reports `refusal-module-foreign` and `refusal-code-duplicate`.

### Declare Shared Domain Contracts Once in the Kernel

**ID:** `litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Shared Domain contracts (`AggregateRoot`, `Entity`, `IAggregateRoot`, `IEntity`, `IValueObject`, `IDomainState`, `IDomainEvent`, `DomainException`, `ITypedId`, `Money`, and shared payment provider values) MUST be declared once in the Kernel assembly and never duplicated in modules.

**Rationale:** Single Kernel definitions keep event harvesting, exception translation, typed-ID binding, and polymorphic serialization consistent across every module.

**Example:** `Claimwick.Kernel` defines `AggregateRoot<TId>`, `IValueObject`, `IDomainState`, `DomainException`, and `Money`; modules reference them directly.

**Checked by:** `dotnet build` reports `LS1026` for redeclaring shared Kernel contracts inside a module.

### Name Aggregate Parts After Their Root

**ID:** `litespec/packs/dotnet/domain#name-aggregate-parts-after-their-root`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** Types owned by an aggregate under `Domain/{Aggregates}/` MUST carry the aggregate root prefix (`{Root}*` or `I{Root}Repository`) so ownership is clear outside the folder.

**Rationale:** Root-prefixed names prevent collisions and ambiguity in handlers, persistence maps, and verification suites, while module-shared concepts live at `Domain/` root or `Domain/{Concept}/` without an aggregate prefix.

**Example:** `ExpenseNumber` and `ExpenseApprovedDomainEvent` live under `Domain/Expenses/`, while module-shared `BillingPeriod` lives directly under `Domain/`.

**Checked by:** `dotnet build` reports `LS1022` for aggregate-owned types missing their root prefix.

### Split a Large Root into One File per Action

**ID:** `litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** An aggregate root MUST stay within 500 executable lines and 25 public members summed across partial declarations, splitting large roots into cohesive per-action partial files when needed.

**Rationale:** Bounded aggregate roots stay cohesive, readable, and easy to review and verify.

**Example:** A large `Expense` root stays under 500 executable lines and extracts cohesive value objects or partial action files rather than growing unboundedly.

**Checked by:** `dotnet build` reports `LS1028` for aggregate roots exceeding the line or public member budget, and `LS3006` for factory or root method parameter bloat.

## Conventions

None.
