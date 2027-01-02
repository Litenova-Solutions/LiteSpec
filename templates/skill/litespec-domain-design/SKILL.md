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

1. Does one aggregate own the invariant or state transition? Place the method directly on the aggregate root in `Domain/<PluralOfAggregateRoot>/<AggregateRoot>.cs`.
2. Does it validate, parse, or compute on a single value or value hierarchy? Place a single-file VO directly beside its aggregate root in `Domain/<PluralOfAggregateRoot>/` (or at module-level `Domain/` when shared across 2+ aggregates), and promote any multi-file value union or sub-concept into its own PascalCase concept folder (`Domain/<PluralOfAggregateRoot>/<Concept>/` or `Domain/<Concept>/`, such as `Invoices/Lines/` or `Domain/Vat/`).
3. Does a stateless business rule or calculation span multiple values with no single owner? Place it in `Domain/<PluralOfAggregateRoot>/Policies/` or a concept folder (`Domain/<Concept>/`) as a stateless `*Policy`, `*Calculator`, `*Factory`, `*Resolver`, or `*Evaluator`. Never create `Domain/Services/` or `*DomainService` (`LS1023`, `LS1035`).
4. Is it a dated statutory constant (tax rate, threshold, legal calendar) with no behavior? Place it in `Rulebooks/` as plain concrete data with zero interfaces and zero dependency injection.

If none fits, stop and name the missing domain concept before writing code.

## Organize Each Aggregate Folder by Business Concept

Keep universal aggregate-root lifecycle mechanics in fixed folders (`Events/`, `Exceptions/`, `States/`, optional `Policies/`) and organize all domain building blocks (value objects, polymorphic unions, and child entities) by business concept rather than technical `ValueObjects/` or `Entities/` buckets:

```text
Domain/
  <SharedVo>.cs                   # Pure algebraic module-shared VOs used by 2+ aggregates (e.g. BillingPeriod; never composite party wrappers)
  <SharedConcept>/                # Multi-file module-shared concepts (e.g. Vat/ with VatRegistration*, VatTreatment*, VatBreakdown)
  <SharedConcept>/Exceptions/     # Concept-owned DomainException subclasses (module-root Domain/Exceptions/ is banned by LS1006)
  <PluralOfAggregateRoot>/
    <AggregateRoot>.cs            # Aggregate root (single file, no UseCases/ partial splits)
    I<AggregateRoot>Repository.cs # Single repository port per aggregate root
    <AggregateRoot>*.cs           # Single-file aggregate-owned VOs (private ctor + static factories)
    <Concept>/                    # Multi-file concepts: polymorphic unions, child IEntity + its VOs, or cohesive sub-concepts (e.g. Lines/, Buyer/)
    Events/                       # Immutable past-tense domain event classes ({AggregateRoot}*DomainEvent)
    Exceptions/                   # One DomainException subclass per violated rule ({AggregateRoot}*DomainException)
    States/                       # Abstract state base (: IDomainState) + sealed derived states
    Policies/                     # Pure stateless cross-concept rule/calculation policies, omitted when unused
```

Rules for aggregate organization:

- **Aggregate folder plural parity (`LS1040`):** Every `AggregateRoot<T>` sits directly inside `Domain/<PluralOfAggregateRoot>/<AggregateRoot>.cs` (using `LiteSpec.Model.Naming.PluralPascal(rootName)`), with no extra subfolders between `Domain/<PluralOfAggregateRoot>/` and the root file. Matching `Infrastructure/Persistence/`, single-aggregate `Application/` and `ModuleApi/` slices, and `WebApi/` endpoints reuse that exact plural folder name.

- Keep one aggregate root and one repository interface per aggregate folder. Never add a second query-only or shadow repository beside it.
- Keep all aggregate methods in the root file `<Aggregate>.cs` so every field, property, and transition is visible together. Do not split aggregate methods into `UseCases/` partial classes, which hide state and invite wide-parameter bags.
- No `ValueObjects/`, `Values/`, or `Entities/` technical buckets: every type already declares its role explicitly (`IEntity`, `IValueObject`, `IDomainState`). Omit empty folders.
- Apply four recursive concept-folder rules (`LS1035`):
  1. **Single-file VOs directly owned by the aggregate root** sit directly beside `<Aggregate>.cs` (avoiding 1-file folder ceremony).
  2. **Sub-VOs owned by another VO (not directly referenced by `<Aggregate>.cs`)** must NOT sit flat beside `<Aggregate>.cs`; promote the owning VO and its sub-VO(s) together into a PascalCase concept folder (for example `Receipts/File/` holding `ReceiptFileMetadata.cs` and `ReceiptMediaType.cs`).
  3. **Keep parent VOs together with their sub-concept folders:** when a composite VO owns nested sub-concept folders (for example `ContactDetails` owning `Address/`, `Email/`, `Banking/`, `Vat/`), place `ContactDetails.cs` inside `Contacts/Details/` alongside those subfolders rather than leaving it orphaned at the aggregate root.
  4. **Apply concept folders recursively and avoid 1-file folders (`LS1035`):** every multi-file polymorphic union (`abstract record : IValueObject`) gets its own PascalCase concept folder under its owning parent (never flat beside `<Aggregate>.cs`, and never piling two distinct polymorphic `abstract record : IValueObject` unions flat in the same folder), and never leave a non-fixed concept folder containing only 1 `.cs` file and 0 subfolders.

```text
Domain/Receipts/
  Receipt.cs
  IReceiptRepository.cs
  File/
    ReceiptFileMetadata.cs
    ReceiptMediaType.cs
  Extraction/
    ReceiptExtraction.cs
    ReceiptConfidenceScore.cs
    Date/
      ReceiptExtractedDate.cs
      ReceiptDateKnown.cs
      ReceiptDateMissing.cs
    Supplier/
      ReceiptExtractedSupplier.cs
      ReceiptSupplierKnown.cs
      ReceiptSupplierMissing.cs
    Amounts/
      ReceiptExtractedAmounts.cs
      ReceiptAmountsKnown.cs
      ReceiptAmountsMissing.cs
    Classification/
      Account/
        ReceiptSuggestedAccount.cs
        ReceiptAccountSuggested.cs
        ReceiptAccountNone.cs
      VatTreatment/
        ReceiptSuggestedVatTreatment.cs
        ReceiptVatTreatmentSuggested.cs
        ReceiptVatTreatmentNone.cs
  Events/
  Exceptions/
  States/
```
- Three-tier naming and placement:
  - Prefix every aggregate-owned type under `Domain/<Aggregate>/` (including inside concept subfolders such as `Invoices/Lines/`) with `{Aggregate}` (`PlanPricing`, `SubscriptionInterval`, `SubscriptionExternalReference`, `MonthlyUsageMetrics`, `InvoiceLine`, `InvoicePaidTicketFeeLine`).
  - Place module-shared algebraic concepts used by 2+ aggregates directly under `Domain/` (`BillingPeriod`, `Domain/Vat/*`) with standalone Ubiquitous Language names and no aggregate prefix. Never promote aggregate-composite wrappers such as `InvoiceParty`, `CustomerDetails`, or `SupplierDetails` to module-shared `Domain/`.
  - Keep product-wide VOs in `<Product>.Kernel/Values/` (`Money`, `Country`, `EuVatNumber`, `DisplayName`, `PaymentProvider`). Organize each product's `<Product>.Kernel` into topic folders (`Identities/`, domain-specific topic folders, and `Values/` -- at most 10 files per folder, zero 1-file folders) rather than mixing product classifications alongside tactical base types or creating a flat >10-file `Values/` bin.
- Never create `Snapshots/`, `Events/Models/`, `*Facts`, `*Spec`, `*Helper`, `*Manager`, `*Util`, `*Common`, or `*Shared` inside `Domain/`.

## Decide When to Split an Aggregate Root (Five-Question Aggregate Split Gate)

Before adding any `*Kind`, `*Type`, `*Role`, or `*LegalForm` discriminator property to an aggregate root, answer these five questions. Any single yes means split into separate aggregate roots (or a closed polymorphic union where specified):

1. **Illegal Operation Test (LSP):** Is any method or state transition legal for variant A and illegal for variant B? If yes, split into separate aggregate roots (for example `Invoice` vs `CreditNote`, never `Invoice` with `InvoiceDocumentKind` throwing inside `MarkPaid`).
2. **Conditional or Sparse State Test:** Are fields, defaults, or invariants valid only for one variant? If yes, split into separate aggregate roots (for example `Customer` vs `Supplier`) or use a closed polymorphic profile union (for example `BusinessProfileSoleProprietorProfile` vs `BusinessProfilePrivateLimitedProfile`).
3. **Lifecycle and Sequence Test:** Do the variants follow different state machines or separate legal numbering streams? If yes, split into separate aggregate roots.
4. **Bounded Context Ownership Test:** Do different modules consume A versus B? If yes, place each aggregate in its owning module (`Customer` in `Invoicing`, `Supplier` in `Expenses`, never a shared `Business/Contact`).
5. **Ubiquitous Language and "UI Merging Is Not Domain Merging":** One business noun with its own invariants is one aggregate root. Unifying Customers and Suppliers into one "Contacts" screen, or Invoices and Credit Notes into one list, is strictly a UI and read-model composition, never a write-side aggregate merge.

Enforce these boundaries with `LS1036` (refusal guards and passive entity-type discriminators on aggregate roots) and `LS1039` (unreachable mutating methods on aggregate roots with no caller in `Application/` or `ModuleApi/`).

## Share Value Objects with the Three-Tier Rule

Never share `IEntity` types across aggregates; reference other aggregates strictly by typed ID (`InvoiceId`, `CustomerId`, `SupplierId`).

- **Tier 1 (Share freely in `<Product>.Kernel/Values/`):** Universal atomic standards, measurements, and typed IDs (`Money`, `CurrencyCode`, `CountryCode`, `Percentage`, `DateRange`, `Iban`, `VatNumber`, `EmailAddress`, `DisplayName`, `PostalAddress`, `Sha256Digest`, typed IDs).
- **Tier 2 (Rare, four-condition gate):** Same-context domain primitives that are (1) strictly immutable, (2) semantically identical, (3) invariant-identical with zero conditional flags, and (4) owned by the same team with the same rate of change. Split the instant any rule diverges.
- **Tier 3 (Never share -- own per aggregate root):** Aggregate-composite concepts (`InvoiceLine` vs `CreditNoteLine`, `InvoiceCustomer` vs `CreditNoteCustomer`, `CustomerDetails` vs `SupplierDetails`). Owning composites per aggregate lets each persisted document schema and invariant evolve independently. Share pure calculation math in Tier 1 primitives or stateless policies, not composite data wrappers.

## Mark Every Domain Role Explicitly

Use the zero-dependency `LiteDomain` package for tactical DDD building blocks instead of hand-rolling base types in each product's `<Product>.Kernel`. `LiteDomain` provides `IEntity`, `IEntity<out TId>`, `Entity<TId>`, `IAggregateRoot`, `IAggregateRoot<out TId>`, `AggregateRoot<TId>`, `IDomainEvent`, `IDomainState`, `IValueObject`, `ITypedId`, `IEntityId<TSelf>`, and `DomainException`. Keep bridge packages out of `Domain/`: use `LiteDomain.LitePersist` (`IPersistedEntityId<TSelf>`) for LitePersist-backed typed IDs in `Kernel/` and `*.Contracts`, and `LiteDomain.LiteBus` (`DomainExceptionRefusalClassifier` / `AddLiteDomainRefusalClassification()`) for Host refusal classification.

Mark domain concepts with their role interfaces so any reader can distinguish an entity, a value object, and a lifecycle state at a glance:

- Aggregate roots inherit `AggregateRoot<TId>` (implementing `IAggregateRoot<out TId> : IAggregateRoot, IEntity<TId>`), which keeps a lazy `List<IDomainEvent>?` buffer and exposes `DomainEvents`, `ClearDomainEvents()`, and `DrainDomainEvents()`.
- Child entities inherit `Entity<TId>` (implementing `IEntity<out TId>` with `protected init` `Id`, empty-ID guard, and identity equality) or implement `IEntity<TId>`.
- Strongly typed IDs implement `IEntityId<TSelf> : ITypedId, ISpanParsable<TSelf>, IEquatable<TSelf>` with static `New()` and `From(Guid)` factories (`LS1012`).
- Explicit per-aggregate repository interfaces (`I<AggregateRoot>Repository`) stay in Domain (`LS1010`). Never add a generic `IRepository<T>` to the Kernel.
- `DomainException` carries only `Code` and a non-empty message guard, with zero HTTP transport status properties (`IsNotFound`, `IsUnprocessable`, `StatusCode`, `HttpStatusCode`) on bases or subclasses (`LS1006`).
- Value objects and closed value hierarchies implement `IValueObject`.
- Lifecycle state hierarchies implement `IDomainState`.

## Group Cohesive Properties into Value Objects and Entities

Do not wait for nullability to introduce a Value Object or Child Entity. Group properties whenever they belong together by domain concept, context, or invariant:

1. Shared invariant: properties that are always validated, computed, or changed together belong in one immutable `IValueObject` (for example `Year` + `Month` in `BillingPeriod`; `Amount` + `Currency` in `Money`; `LegalName` + `AddressLines` + `Country` + `VatRegistration` in `InvoiceCustomer`, owned by `Invoice`).
2. Conceptual cohesion: when an aggregate root accumulates flat primitives that answer one distinct business question, extract a named `IValueObject` even when every field is required and non-nullable (for example `PlanPricing`, `PlanAllowance`, `VatBreakdown`, `PlanReference`, `SubscriptionExternalReference`). The aggregate root should read as a small composition of domain concepts rather than a 15-field property bag.
3. Value Object vs Child Entity: if the grouped concept has no identity of its own and is replaced wholesale when changed, model it as an immutable `IValueObject`. If it keeps a stable identity across mutations over time (for example an event session or order line), model it as a child `IEntity`. Both live together inside their business concept folder (for example `Orders/Lines/` or `Events/Sessions/`), never split across separate `Entities/` and `ValueObjects/` folders.
4. Avoid over-fragmentation: wrap a single primitive only when it enforces a typed identity, a closed set, or a format/domain invariant (`PlanId`, `PlanCode`, `EuVatNumber`, `InvoiceNumber`). Leave plain counts, booleans, and timestamps unwrapped when they have no standalone invariant.

## Eliminate Nullability and Primitive Obsession

Nullability in `Domain/` hides missing concepts and forces defensive null checks everywhere.

- Zero nullable properties and zero raw C# `enum`s on domain aggregates and value objects (including external enums from non-BCL namespaces, `LS1038`). Model optionality, lifecycles, and every rich or extensible domain discriminator as a closed polymorphic union (`abstract record` implementing `IValueObject` or `IDomainState` with top-level sealed concrete cases, one type per file):
  - `VatRegistration`: `VatRegistrationNone`, `VatRegistrationUnverified`, `VatRegistrationVerified` (constructed via static factories `VatRegistration.None()`, `VatRegistration.Unverified(number)`, `VatRegistration.Verified(number, verifiedAt)`, `VatRegistration.FromInput(...)`).
  - `InvoiceLine`: `InvoicePaidTicketFeeLine`, `InvoiceFreeTicketOverageLine` (carrying `IssuedFreeTickets`, `IncludedAllowance`, `ChargeableTickets`), `InvoiceEmailOverageLine` (carrying `EmailsSent`, `IncludedAllowance`, `BlockSize`, `ChargeableBlocks`), avoiding flat `*Kind` enums that force nullable fields when cases grow data.
  - `VatTreatment`: `VatTreatmentDutchStandard`, `VatTreatmentEuReverseCharge`, `VatTreatmentNonEuExport`.
  - `PlanState`: `PlanDraftState`, `PlanPublishedState` (with `public DateTimeOffset EffectiveFrom { get; }`), `PlanRetiredState` (with `public DateTimeOffset EffectiveFrom { get; }` and `public DateTimeOffset RetiredAt { get; }`). Never declare dead or single-case `IDomainState` hierarchies (a state union with only one concrete case adds indirection with no transition).
- Mandatory Value Object checklist (`LS1033`):
  - Check `<Product>.Kernel/Values/` before creating a new VO.
  - Never store raw `string` properties for format-invariant concepts: IBAN, email address, VAT number, KvK number, currency or country code, postal code, phone number, URL/URI, content hash / SHA-256 hex, media/content type, scope, postal address, or bounded display names.
  - Never declare or invoke `Regex` or `[GeneratedRegex]` directly inside an `AggregateRoot`; keep format validation inside the owning `IValueObject`.
- Refuse sparse nullable input bags: do not build mutable `With*` chains plus a discriminator enum/code where unrelated fields are nullable. Use explicit factory methods per variant or a closed polymorphic union (`abstract record` with sealed concrete cases).
- Consistent construction and value equality:
  - Never declare primary constructors on any `class`, `struct`, `record`, or `record struct` across production or verification code (`LS3005`). Use explicit constructors assigning `private readonly` fields or `{ get; }` properties, or explicit `required` + `init` properties.
  - Every `IValueObject` uses a `private` constructor plus named static factory methods (`Create`, `FromCode`, `Format`, `FromStored`, `From`, `Empty`, or base-union factories on polymorphic VOs) and structural value equality (`readonly record struct` for flat data-less fixed codes and scalar wrappers; non-positional `sealed record` with `{ get; }` properties for multi-field VOs and polymorphic unions, overriding `Equals`/`GetHashCode` when holding collections and avoiding concrete non-record classes that do not override `Equals(object?)`; `LS1031`).
  - Never place an `AggregateRoot` or `IEntity` reference (directly or inside a collection) on an `IValueObject` (`LS1016`).
  - Never accumulate flag bags (`LS1034`): avoid `*Flags` value objects with 2+ stored boolean auto-properties or entities/roots with 3+ stored boolean auto-properties. Replace unvalidated dual-field mutually exclusive VOs (such as separate `Debit` and `Credit` amounts where only one may be non-zero) with a closed posting union.
  - Lifecycle `IDomainState` transitions use `new` inside the aggregate root (`new PlanDraftState()`, `new PlanPublishedState(effectiveFrom)`); never add `.Instance` static singletons to zero-field states.
- Exhaustive switches with throwing discard arms (`LS1013`): in every production layer, switching over a closed `IDomainState` or `IValueObject` hierarchy must handle every sealed case explicitly and throw (for example `throw new UnreachableException(...)`) in `_` or `default:`. Never return a silent fallback (`_ => null`, `_ => default`, `_ => Status.Draft`).
- No raw string checks on closed codes (`LS1032`): in `Domain/` and `Application/`, never call `.Code.Contains(...)`, `.StartsWith(...)`, `.EndsWith(...)`, or compare `.Code` to a string literal outside the closed type itself. Pattern-match the closed type or expose a typed member.
- No `"Placeholder"` or dummy default constructors. Domain objects are only created in a valid state through named factory methods (`Create`, `Draft`, `Issue`, `FromCode`, `FromStored`, `Format`). Persistence (`LitePersist`) hydrates private constructors and fields via compile-time `[UnsafeAccessor]` with zero reflection and zero public parameterless constructors.
- Keep external payment processors and third-party vendors out of `Domain/`. Never embed vendor names (such as Stripe, Mollie, or Adyen) or vendor wire status strings (such as `"past_due"` or `"canceled"`) inside `Domain/`. Store a generic `PaymentProvider` value object (`<Product>.Kernel.Values`) alongside external references (`SubscriptionExternalReference`) and translate vendor-native payloads strictly at the outer webhook or adapter edge.
- Strongly-typed identities and flat fixed codes. Typed IDs (`PlanId`, `SubscriptionId`) wrap `Guid` (`Guid.CreateVersion7()`) via `readonly record struct` in `<Module>.Contracts/<Aggregate>/`. Reserve single-scalar closed-code structs (`PaymentProvider`, `SubscriptionInterval`, `SubscriptionExternalStatus`) strictly for flat, data-less fixed vocabularies validated in `FromCode(...)`.
- Temporal types and naming. Never declare bare `System.DateTime` in `Domain/` or `Contracts/` (`LS1029`). Use `DateTimeOffset` for UTC instants named `*At` without a `Utc` suffix (`LS3012`), `DateOnly` for calendar dates named `*Date`, and `TimeOnly` (with an explicit IANA timezone value object when needed) for wall-clock times. Static helper calls such as `DateTime.DaysInMonth` and `DateTime.IsLeapYear` remain allowed.

## Document Hand-Written Domain Contracts Clearly

Because `Domain/` is hand-written rather than generated, enable `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and write compiler-verified multi-line XML documentation with 4-space-indented content inside `<summary>` and `<remarks>` tags:

- Tier 1 (Aggregate Roots, Aggregate Root public use-case methods, Repository ports, Domain Policies, and non-trivial Value Objects): document `<summary>`, multi-paragraph `<remarks>` (lifecycle preconditions, scenarios and branches, and raised domain events), `<param>`, `<returns>`, and every caller-facing `<exception cref="..." />`.
- Tier 2 (Properties, simple VOs, Events, Exceptions, States): write concise multi-line `<summary>` prose without `"Gets the..."` or `"Initializes a new instance..."` filler.

## Keep the Domain Language-Agnostic

Domain aggregates, value objects, events, and domain services must never hardcode English prose, formatted sentences, fallback placeholders, or UI copy.

- Ban literal display strings such as `"Unknown ..."`, `"-"`, `$"Reversal of ..."`, `$"Credit note for ..."`, and localized reminder or email prose inside aggregates, value objects, domain events, and domain services.
- Emit polymorphic domain cases (`InvoicePaidTicketFeeLine`, `InvoiceFreeTicketOverageLine`, `VatTreatmentEuReverseCharge`) and structured data (`Quantity`, `UnitAmount`, `NetAmount`, `RequiresStatutoryVatNote`).
- Localization, invoice wording, and display labels belong strictly at the outer consumer edge (frontends, PDF renderers, email templates).

## Raise Immutable Facts and Specific Domain Exceptions

- Every state transition raises an immutable past-tense domain event `sealed class` with `required ... { get; init; }` properties in `Events/` (for example `PlanPublishedDomainEvent`, `CreditNoteIssuedDomainEvent`).
- Every violated business invariant throws a dedicated `DomainException` subclass in `Domain/<AggregateOrConcept>/Exceptions/` (never module-root `Domain/Exceptions/`, `LS1006`; kernel projects may use `Kernel/Domain/Exceptions/`) carrying a stable refusal code from `<Module>RefusalCodes` (for example `CreditNoteExceedsInvoiceDomainException`) and no HTTP status flags (`IsNotFound`, `IsUnprocessable`, `StatusCode`, `HttpStatusCode`).
- Keep aggregates inside a strict cohesion budget (at most 500 executable lines and 25 public members; `LS1028`).
- Keep dated statutory rules, rates, thresholds, deadlines, and starter charts out of Domain constants and out of variant-set logic: read them through narrow, Model-owned rulebook interfaces (`LS2038`, `LS2039`, `LS2040`; see `litespec-application-design`).

## Refuse Common Shortcuts

Do not model optional state with nullable properties on the root, entities, value objects, or states (`LS1030`). BAD:

```csharp
public DateTimeOffset? EffectiveFrom { get; private set; }
public DateTimeOffset? RetiredAt { get; private set; }
```

GOOD:

```csharp
public PlanState State { get; private set; } // PlanDraftState | PlanPublishedState { EffectiveFrom } | PlanRetiredState { EffectiveFrom, RetiredAt }
```

Do not put raw format-invariant strings or `Regex` in an aggregate root (`LS1033`). BAD:

```csharp
public string SupplierIban { get; private set; }
public string Sha256Hex { get; private set; }
[GeneratedRegex(@"^NL\d{2}")] private static partial Regex IbanPattern();
```

GOOD:

```csharp
public Iban SupplierIban { get; private set; }
public Sha256Digest ContentDigest { get; private set; }
```

Do not return a silent fallback from a switch discard arm (`LS1013`). BAD:

```csharp
var label = state switch
{
    PlanDraftState => "draft",
    PlanPublishedState => "published",
    _ => "unknown",
};
```

GOOD:

```csharp
var label = state switch
{
    PlanDraftState => "draft",
    PlanPublishedState => "published",
    PlanRetiredState => "retired",
    _ => throw new UnreachableException($"Unhandled state: {state.GetType().Name}"),
};
```

Do not sniff closed-code strings outside the closed type (`LS1032`). BAD:

```csharp
if (treatment.Code.Contains("reverse") || treatment.Code == "eu_reverse_charge")
```

GOOD:

```csharp
if (treatment is VatTreatmentEuReverseCharge)
```

Do not pack booleans into a `*Flags` value object (`LS1034`) or dual-field mutually exclusive VO. BAD:

```csharp
internal sealed record PostingAmount : IValueObject
{
    public decimal Debit { get; }
    public decimal Credit { get; }
}

internal sealed record NotificationFlags : IValueObject
{
    public bool SendEmail { get; }
    public bool SendSms { get; }
}
```

GOOD:

```csharp
internal abstract record PostingAmount : IValueObject;
internal sealed record DebitPosting : PostingAmount { public Money Amount { get; } }
internal sealed record CreditPosting : PostingAmount { public Money Amount { get; } }
```

Do not hold entities inside a value object (`LS1016`) or skip equality overrides on collections (`LS1031`). BAD:

```csharp
internal sealed record OrderSnapshot : IValueObject
{
    public IReadOnlyList<OrderLine> Lines { get; }
}
```

GOOD:

```csharp
internal sealed record OrderLineSummary : IValueObject
{
    public IReadOnlyList<OrderLineCode> Codes { get; }
    public bool Equals(OrderLineSummary? other) =>
        other is not null && Codes.SequenceEqual(other.Codes);
    public override int GetHashCode() =>
        Codes.Aggregate(0, (h, c) => HashCode.Combine(h, c));
}
```

Do not put English prose or fallback strings in domain invoice lines or events. BAD:

```csharp
lines.Add(new InvoiceLine($"Reversal of {original.Number}", ...));
```

GOOD:

```csharp
lines.Add(InvoiceLine.Reversal(original.Id, original.Number, lineNet));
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

Do not use throwaway nullable input bags (`With*` chains) to smuggle many arguments into an aggregate method. BAD:

```csharp
var spec = new CreditNoteIssueSpec(id, invoice, amount, reason, now);
CreditNote.Issue(spec);
```

GOOD:

```csharp
CreditNote.Issue(creditNoteId, invoice, number, netAmount, reason, now);
```

Do not merge distinct business nouns behind a `*Kind` discriminator (`LS1036`). BAD:

```csharp
// Shared Business/Contact with sparse conditional fields and a passive kind discriminator
internal sealed class Contact : AggregateRoot<ContactId>
{
    public ContactKind Kind { get; private set; }
    public string? DefaultPaymentTerms { get; private set; } // Customer only
    public string? DefaultExpenseAccount { get; private set; } // Supplier only
}

// Merged Invoice throwing on illegal CreditNote operations
internal sealed class Invoice : AggregateRoot<InvoiceId>
{
    public InvoiceDocumentKind Kind { get; private set; }
    public void MarkPaid(DateTimeOffset paidAt)
    {
        if (Kind == InvoiceDocumentKind.CreditNote)
            throw new InvalidOperationException("Credit notes cannot be paid.");
    }
}
```

GOOD:

```csharp
// Separate aggregates owned by their bounded contexts; compose a "Contacts" screen in UI/read models
internal sealed class Customer : AggregateRoot<CustomerId> { /* Invoicing/Domain/Customers/ */ }
internal sealed class Supplier : AggregateRoot<SupplierId> { /* Expenses/Domain/Suppliers/ */ }

// Separate lifecycle and numbering streams
internal sealed class Invoice : AggregateRoot<InvoiceId> { public void MarkPaid(DateTimeOffset paidAt) { ... } }
internal sealed class CreditNote : AggregateRoot<CreditNoteId> { public void ApplyToInvoice(InvoiceId invoiceId, Money amount) { ... } }
```

Do not reference external non-BCL enums in `Domain/` (`LS1038`). BAD:

```csharp
using MyApp.Regulations;

internal sealed class Expense : AggregateRoot<ExpenseId>
{
    public SystemAccountRole AccountRole { get; private set; } // external enum
}
```

GOOD:

```csharp
internal sealed class Expense : AggregateRoot<ExpenseId>
{
    public AccountRoleCode AccountRole { get; private set; } // Domain closed value object
}
```

Do not leave dead mutating methods on an aggregate root with no caller in `Application/` or `ModuleApi/` (`LS1039`). BAD:

```csharp
internal sealed class Invoice : AggregateRoot<InvoiceId>
{
    public void ArchiveLegacy(DateTimeOffset archivedAt) => State = new InvoiceArchivedState(archivedAt); // never invoked
}
```

GOOD:

```csharp
// Remove unreachable mutations, or wire them to an explicit Application use-case command handler.
```
