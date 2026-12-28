---
name: litespec-domain-design
description: Design a Domain aggregate, entity, value object hierarchy, closed state union, policy, or rulebook in a LiteSpec .NET backend. Load before adding or restructuring Domain types.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Domain Design Skill

This skill governs the Domain layer of a LiteSpec .NET backend. Domain code is pure, language-agnostic, type-safe C# with zero persistence, HTTP, or UI dependencies.

## Place New Behavior with Four Questions

Ask these questions in order. The first yes names the home.

1. Does one aggregate own the invariant or state transition? Place the method directly on the aggregate root in `Domain/<Aggregate>/<Aggregate>.cs`.
2. Does it validate, parse, or compute on a single value or value hierarchy? Place a single-file VO directly beside its aggregate root in `Domain/<Aggregate>/` (or at module-level `Domain/` when shared across 2+ aggregates), and promote any multi-file value union or sub-concept into its own PascalCase concept folder (`Domain/<Aggregate>/<Concept>/` or `Domain/<Concept>/`, such as `Invoices/Lines/` or `Domain/Vat/`).
3. Does a stateless business rule or calculation span multiple values with no single owner? Place it in `Domain/<Aggregate>/Policies/` (or rarely `Domain/Services/`).
4. Is it a dated statutory constant (tax rate, threshold, legal calendar) with no behavior? Place it in `Rulebooks/` as plain concrete data with zero interfaces and zero dependency injection.

If none fits, stop and name the missing domain concept before writing code.

## Organize Each Aggregate Folder by Business Concept

Keep universal aggregate-root lifecycle mechanics in fixed folders (`Events/`, `Exceptions/`, `States/`, optional `Policies/`) and organize all domain building blocks (value objects, polymorphic unions, and child entities) by business concept rather than technical `ValueObjects/` or `Entities/` buckets:

```text
Domain/
  <SharedVo>.cs                   # Single-file module-shared VOs used by 2+ aggregates (e.g. BillingPeriod, InvoiceParty)
  <SharedConcept>/                # Multi-file module-shared concepts (e.g. Vat/ with VatRegistration*, VatTreatment*, VatBreakdown)
  Exceptions/                     # Module-shared DomainException subclasses (when used across aggregates)
  <Aggregate>/
    <Aggregate>.cs                # Aggregate root (single file, no UseCases/ partial splits)
    I<Aggregate>Repository.cs     # Single repository port per aggregate root
    <Aggregate>*.cs               # Single-file aggregate-owned VOs (private ctor + static factories)
    <Concept>/                    # Multi-file concepts: polymorphic unions, child IEntity + its VOs, or cohesive sub-concepts (e.g. Lines/, Buyer/)
    Events/                       # Immutable past-tense domain event classes ({Aggregate}*DomainEvent)
    Exceptions/                   # One DomainException subclass per violated rule ({Aggregate}*DomainException)
    States/                       # Abstract state base (: IDomainState) + sealed derived states
    Policies/                     # Pure stateless cross-concept rule/calculation policies, omitted when unused
```

Rules for aggregate organization:

- Keep one aggregate root and one repository interface per aggregate folder. Never add a second query-only or shadow repository beside it.
- Keep all aggregate methods in the root file `<Aggregate>.cs` so every field, property, and transition is visible together. Do not split aggregate methods into `UseCases/` partial classes, which hide state and invite wide-parameter bags.
- No `ValueObjects/`, `Values/`, or `Entities/` technical buckets: every type already declares its role explicitly (`IEntity`, `IValueObject`, `IDomainState`). Keep single-file VOs directly beside `<Aggregate>.cs` (avoiding 1-file folder ceremony), and the moment a concept holds 2+ types (a polymorphic union like `Invoices/Lines/`, a child `IEntity` plus its supporting VOs like `Orders/Lines/`, or a cohesive sub-concept like `Domain/Vat/` or `Orders/Buyer/`) or an aggregate root nears 10 files, give it a PascalCase concept folder directly under `Domain/<Aggregate>/` (or `Domain/` when module-shared). Omit empty folders.
- Three-tier naming and placement:
  - Prefix every aggregate-owned type under `Domain/<Aggregate>/` (including inside concept subfolders such as `Invoices/Lines/`) with `{Aggregate}` (`PlanPricing`, `SubscriptionInterval`, `SubscriptionExternalReference`, `MonthlyUsageMetrics`, `InvoiceLine`, `InvoicePaidTicketFeeLine`).
  - Place module-shared concepts used by 2+ aggregates directly under `Domain/` (`BillingPeriod`, `InvoiceParty`, `Domain/Vat/*`) with standalone Ubiquitous Language names and no aggregate prefix.
  - Keep product-wide VOs in `<Product>.Kernel/Values/` (`Money`, `Country`, `EuVatNumber`, `DisplayName`, `PaymentProvider`).
- Never create `Snapshots/`, `Events/Models/`, `*Facts`, `*Spec`, `*Helper`, `*Manager`, `*Util`, `*Common`, or `*Shared` inside `Domain/`.

## Mark Every Domain Role Explicitly

Mark domain concepts with their kernel role interfaces so any reader can distinguish an entity, a value object, and a lifecycle state at a glance:

- Aggregate roots inherit `AggregateRoot<TId>` (which implements `IEntity`).
- Child entities implement `IEntity` (with their own typed ID).
- Value objects and closed value hierarchies implement `IValueObject`.
- Lifecycle state hierarchies implement `IDomainState`.

## Group Cohesive Properties into Value Objects and Entities

Do not wait for nullability to introduce a Value Object or Child Entity. Group properties whenever they belong together by domain concept, context, or invariant:

1. Shared invariant: properties that are always validated, computed, or changed together belong in one immutable `IValueObject` (for example `Year` + `Month` in `BillingPeriod`; `Amount` + `Currency` in `Money`; `LegalName` + `AddressLines` + `Country` + `VatRegistration` in `InvoiceParty`).
2. Conceptual cohesion: when an aggregate root accumulates flat primitives that answer one distinct business question, extract a named `IValueObject` even when every field is required and non-nullable (for example `PlanPricing`, `PlanAllowance`, `VatBreakdown`, `PlanReference`, `SubscriptionExternalReference`). The aggregate root should read as a small composition of domain concepts rather than a 15-field property bag.
3. Value Object vs Child Entity: if the grouped concept has no identity of its own and is replaced wholesale when changed, model it as an immutable `IValueObject`. If it keeps a stable identity across mutations over time (for example an event session or order line), model it as a child `IEntity`. Both live together inside their business concept folder (for example `Orders/Lines/` or `Events/Sessions/`), never split across separate `Entities/` and `ValueObjects/` folders.
4. Avoid over-fragmentation: wrap a single primitive only when it enforces a typed identity, a closed set, or a format/domain invariant (`PlanId`, `PlanCode`, `EuVatNumber`, `InvoiceNumber`). Leave plain counts, booleans, and timestamps unwrapped when they have no standalone invariant.

## Eliminate Nullability and Primitive Obsession

Nullability in `Domain/` hides missing concepts and forces defensive null checks everywhere.

- Zero nullable properties and zero raw C# `enum`s on domain aggregates and value objects. Model optionality, lifecycles, and every rich or extensible domain discriminator as a closed polymorphic union (`abstract record` implementing `IValueObject` or `IDomainState` with top-level sealed concrete cases, one type per file):
  - `VatRegistration`: `VatRegistrationNone`, `VatRegistrationUnverified`, `VatRegistrationVerified` (constructed via static factories `VatRegistration.None()`, `VatRegistration.Unverified(number)`, `VatRegistration.Verified(number, verifiedAt)`, `VatRegistration.FromInput(...)`).
  - `InvoiceLine`: `InvoicePaidTicketFeeLine`, `InvoiceFreeTicketOverageLine` (carrying `IssuedFreeTickets`, `IncludedAllowance`, `ChargeableTickets`), `InvoiceEmailOverageLine` (carrying `EmailsSent`, `IncludedAllowance`, `BlockSize`, `ChargeableBlocks`), avoiding flat `*Kind` enums that force nullable fields when cases grow data.
  - `VatTreatment`: `VatTreatmentDutchStandard`, `VatTreatmentEuReverseCharge`, `VatTreatmentNonEuExport`.
  - `PlanState`: `PlanDraftState`, `PlanPublishedState(EffectiveFrom)`, `PlanRetiredState(EffectiveFrom, RetiredAt)`.
- Consistent construction and value equality:
  - Every `IValueObject` uses a `private` constructor plus named static factory methods (`Create`, `FromCode`, `Format`, `FromStored`, `From`, `Empty`, or base-union factories on polymorphic VOs) and structural value equality (`readonly record struct` for flat data-less fixed codes and scalar wrappers; non-positional `sealed record` with `{ get; }` properties for multi-field VOs and polymorphic unions, overriding `Equals`/`GetHashCode` when holding collections).
  - Lifecycle `IDomainState` transitions use `new` inside the aggregate root (`new PlanDraftState()`, `new PlanPublishedState(effectiveFrom)`); never add `.Instance` static singletons to zero-field states.
- No `"Placeholder"` or dummy default constructors. Domain objects are only created in a valid state through named factory methods (`Create`, `Draft`, `Issue`, `FromCode`, `FromStored`, `Format`). Persistence (`LitePersist`) hydrates private constructors and fields via compile-time `[UnsafeAccessor]` with zero reflection and zero public parameterless constructors.
- Keep external payment processors and third-party vendors out of `Domain/`. Never embed vendor names (such as Stripe, Mollie, or Adyen) or vendor wire status strings (such as `"past_due"` or `"canceled"`) inside `Domain/`. Store a generic `PaymentProvider` value object (`<Product>.Kernel.Values`) alongside external references (`SubscriptionExternalReference`) and translate vendor-native payloads strictly at the outer webhook or adapter edge.
- Strongly-typed identities and flat fixed codes. Typed IDs (`PlanId`, `SubscriptionId`) wrap `Guid` (`Guid.CreateVersion7()`) via `readonly record struct` in `<Module>.Contracts/<Aggregate>/`. Reserve single-scalar closed-code structs (`PaymentProvider`, `SubscriptionInterval`, `SubscriptionExternalStatus`) strictly for flat, data-less fixed vocabularies validated in `FromCode(...)`.

## Document Hand-Written Domain Contracts Clearly

Because `Domain/` is hand-written rather than generated, enable `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and write compiler-verified multi-line XML documentation with 4-space-indented content inside `<summary>` and `<remarks>` tags:

- Tier 1 (Aggregate Roots, Aggregate Root public use-case methods, Repository ports, Domain Policies, and non-trivial Value Objects): document `<summary>`, multi-paragraph `<remarks>` (lifecycle preconditions, scenarios and branches, and raised domain events), `<param>`, `<returns>`, and every caller-facing `<exception cref="..." />`.
- Tier 2 (Properties, simple VOs, Events, Exceptions, States): write concise multi-line `<summary>` prose without `"Gets the..."` or `"Initializes a new instance..."` filler.

## Keep the Domain Language-Agnostic

Domain aggregates, value objects, and events must never hardcode English prose, formatted sentences, or UI copy.

- Emit polymorphic domain cases (`InvoicePaidTicketFeeLine`, `InvoiceFreeTicketOverageLine`, `VatTreatmentEuReverseCharge`) and structured data (`Quantity`, `UnitAmount`, `NetAmount`, `RequiresStatutoryVatNote`).
- Localization, invoice wording, and display labels belong strictly at the outer consumer edge (frontends, PDF renderers, email templates).

## Raise Immutable Facts and Specific Domain Exceptions

- Every state transition raises an immutable past-tense domain event `sealed class` with `required ... { get; init; }` properties in `Events/` (for example `PlanPublishedDomainEvent`, `CreditNoteIssuedDomainEvent`).
- Every violated business invariant throws a dedicated `DomainException` subclass in `Exceptions/` (or module-level `Domain/Exceptions/` for module-shared VOs) carrying a stable refusal code from `<Module>RefusalCodes` (for example `CreditNoteExceedsInvoiceDomainException`).
- Keep aggregates inside a strict cohesion budget (at most 500 executable lines and 25 public members; `LS1028`).

## Refuse Four Shortcuts

Do not model optional state with nullable properties on the root. BAD:

```csharp
public DateTimeOffset? EffectiveFrom { get; private set; }
public DateTimeOffset? RetiredAt { get; private set; }
```

GOOD:

```csharp
public PlanState State { get; private set; } // PlanDraftState | PlanPublishedState(EffectiveFrom) | PlanRetiredState(EffectiveFrom, RetiredAt)
```

Do not put English prose in domain invoice lines. BAD:

```csharp
lines.Add(new InvoiceLine($"Paid ticket fees ({count} tickets)", ...));
```

GOOD:

```csharp
lines.Add(InvoiceLine.PaidTicketFee(count, unitFee, lineNet));
```

Do not mix `.Instance` singletons with constructors across sibling states. BAD:

```csharp
State = PlanDraftState.Instance;
State = new PlanPublishedState(effectiveFrom);
```

GOOD:

```csharp
State = new PlanDraftState();
State = new PlanPublishedState(effectiveFrom);
```

Do not use throwaway input bags to smuggle many arguments into an aggregate method. BAD:

```csharp
var spec = new CreditNoteIssueSpec(id, invoice, amount, reason, now);
CreditNote.Issue(spec);
```

GOOD:

```csharp
CreditNote.Issue(creditNoteId, invoice, number, netAmount, reason, now);
```
