---
name: litespec-domain-design
description: Design a Domain aggregate, entity, value object hierarchy, closed state union, policy, or rulebook in a LiteSpec .NET backend. Load before adding or restructuring Domain types.
metadata:
  generated-by: litespec
  litespec-release: 7.0.0
---

# Domain Design Skill

This skill governs the Domain layer of a LiteSpec .NET backend. Domain code is pure, language-agnostic, type-safe C# with zero persistence, HTTP, or UI dependencies.

## Place New Behavior with Four Questions

Ask these questions in order. The first yes names the home.

1. Does one aggregate own the invariant or state transition? Place the method directly on the aggregate root in `Domain/<Aggregate>/<Aggregate>.cs`.
2. Does it validate, parse, or compute on a single value or value hierarchy? Place it on a value object in `Domain/<Aggregate>/ValueObjects/`.
3. Does a stateless business rule or calculation span multiple values with no single owner? Place it in `Domain/<Aggregate>/Policies/` (or rarely `Domain/Services/`).
4. Is it a dated statutory constant (tax rate, threshold, legal calendar) with no behavior? Place it in `Rulebooks/` as plain concrete data with zero interfaces and zero dependency injection.

If none fits, stop and name the missing domain concept before writing code.

## Organize Each Aggregate Folder Cleanly

Keep the aggregate root folder strictly to the aggregate root and its single repository interface. Move every supporting concept into its own concept folder:

```text
Domain/<Aggregate>/
  <Aggregate>.cs                # Aggregate root (single file, no UseCases/ partial splits)
  I<Aggregate>Repository.cs     # Single repository port per aggregate root
  Events/                       # Immutable past-tense domain event classes
  Exceptions/                   # One DomainException subclass per violated rule
  States/                       # Abstract state base (: IDomainState) + sealed derived states
  ValueObjects/                 # Immutable value objects (: IValueObject) and closed value unions
  Entities/                     # Child entities (: IEntity), omitted when the aggregate has none
  Policies/                     # Pure stateless rule/calculation policies, omitted when unused
```

Rules for aggregate organization:

- Keep **one aggregate root** and **one repository interface** per aggregate folder. Never add a second query-only or shadow repository beside it.
- Keep all aggregate methods in the root file `<Aggregate>.cs` so every field, property, and transition is visible together. Do not split aggregate methods into `UseCases/` partial classes, which hide state and invite wide-parameter bags.
- Use `ValueObjects/` (never `Values/`). Omit empty concept folders.
- Never create `Snapshots/`, `Events/Models/`, `*Facts`, `*Spec`, `*Helper`, `*Manager`, `*Util`, `*Common`, or `*Shared` inside `Domain/`.

## Mark Every Domain Role Explicitly

Mark domain concepts with their kernel role interfaces so any reader can distinguish an entity, a value object, and a lifecycle state at a glance:

- Aggregate roots inherit `AggregateRoot<TId>` (which implements `IEntity`).
- Child entities implement `IEntity` (with their own typed ID).
- Value objects and closed value hierarchies implement `IValueObject`.
- Lifecycle state hierarchies implement `IDomainState`.

## Group Cohesive Properties into Value Objects and Entities

Do not wait for nullability to introduce a Value Object or Child Entity. Group properties whenever they belong together by domain concept, context, or invariant:

1. **Shared invariant:** Properties that are always validated, computed, or changed together belong in one immutable `IValueObject` (for example `Year` + `Month` -> `BillingPeriod`; `Amount` + `Currency` -> `Money`; `LegalName` + `AddressLines` + `Country` + `VatRegistration` -> `InvoiceParty`).
2. **Conceptual cohesion:** When an aggregate root accumulates flat primitives that answer one distinct business question, extract a named `IValueObject` even when every field is required and non-nullable (for example `PlanPricing`, `PlanAllowance`, `VatBreakdown`, `PlanReference`, `ExternalSubscriptionReference`). The aggregate root should read as a small composition of domain concepts rather than a 15-field property bag.
3. **Value Object vs Child Entity:** If the grouped concept has no identity of its own and is replaced wholesale when changed, model it as an immutable `IValueObject` under `ValueObjects/`. If it keeps a stable identity across mutations over time (for example an event session or ticket item inside an order), model it as a child `IEntity` under `Entities/`.
4. **Avoid over-fragmentation:** Wrap a single primitive only when it enforces a typed identity, a closed set, or a format/domain invariant (`PlanId`, `PlanCode`, `EuVatNumber`, `InvoiceNumber`). Leave plain counts, booleans, and timestamps unwrapped when they have no standalone invariant.

## Eliminate Nullability and Primitive Obsession

Nullability in `Domain/` hides missing concepts and forces defensive null checks everywhere.

- **Zero nullable properties on domain aggregates and value objects.** When a concept can be absent or take distinct shapes, model a closed polymorphic union (`abstract class` implementing `IValueObject` or `IDomainState` with sealed concrete cases):
  - Example: `VatRegistration` -> `NoVatRegistration`, `UnverifiedVatRegistration(EuVatNumber Number)`, `VerifiedVatRegistration(EuVatNumber Number, DateTimeOffset VerifiedAt)`.
  - Example: `PlanState` -> `PlanDraftState`, `PlanPublishedState(DateTimeOffset EffectiveFrom)`, `PlanRetiredState(DateTimeOffset EffectiveFrom, DateTimeOffset RetiredAt)`.
- **Consistent constructors across all state and union cases.** Never add `.Instance` static singletons to zero-field states (`new PlanDraftState()`, never `PlanDraftState.Instance`).
- **No `"Placeholder"` or dummy default constructors.** Domain objects are only created in a valid state through named factory methods (`Create`, `Draft`, `Issue`, `FromCode`, `FromStored`, `Format`). Persistence (`LitePersist`) hydrates private constructors/fields via compile-time `[UnsafeAccessor]` with zero reflection and zero public parameterless constructors.
- **Strongly-typed identities and closed codes.** Typed IDs (`PlanId`, `SubscriptionId`) wrap `Guid` (`Guid.CreateVersion7()`) via `readonly record struct` in `<Module>.Contracts/<Aggregate>/`. Closed codes (`VatTreatment`, `InvoiceLineKind`, `BillingInterval`) validate against a closed set in `FromCode(...)` and reject unknown strings with a domain exception.

## Keep the Domain Language-Agnostic

Domain aggregates, value objects, and events must never hardcode English prose, formatted sentences, or UI copy.

- Emit semantic codes (`InvoiceLineKind.PaidTickets`, `VatTreatment.EuReverseCharge`) and structured data (`Quantity`, `UnitAmount`, `NetAmount`, `RequiresStatutoryVatNote`).
- Localization, invoice wording, and display labels belong strictly at the outer consumer edge (frontends, PDF renderers, email templates).

## Raise Immutable Facts and Specific Domain Exceptions

- Every state transition raises an immutable past-tense domain event in `Events/` (for example `PlanPublishedDomainEvent`, `CreditNoteIssuedDomainEvent`).
- Every violated business invariant throws a dedicated `DomainException` subclass in `Exceptions/` carrying a stable refusal code from `<Module>RefusalCodes` (for example `CreditNoteExceedsInvoiceDomainException`).
- Keep aggregates inside a strict cohesion budget (<= 500 executable lines and <= 25 public members; `LS1028`).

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
lines.Add(InvoiceLine.Create(InvoiceLineKind.PaidTickets, count, unitFee, lineNet));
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
var spec = new CreditNoteIssueSpec(id, statement, amount, reason, now);
CreditNote.Issue(spec);
```

GOOD:

```csharp
CreditNote.Issue(creditNoteId, statement, number, netAmount, reason, now);
```
