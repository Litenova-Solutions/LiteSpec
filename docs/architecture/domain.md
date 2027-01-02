# Domain Layer

The Domain layer inside each module (`apps/api/Modules/<Module>/<Product>.<Module>/Domain/`) owns pure business state, invariants, lifecycle transitions, domain events, domain exceptions, and repository ports. Every rule in this guide is enforced at compile time by `LS1xxx` Roslyn analyzers.

## Concept-First Folder Structure

Organize Domain by aggregate and Ubiquitous Language concept, never by technical bucket (`LS2103`). Every `AggregateRoot<T>` sits directly in `Domain/<PluralOfAggregateRoot>/<AggregateRoot>.cs`, and matching persistence maps/repositories, single-aggregate `Application/`/`ModuleApi/` slices, and `WebApi/` endpoints reuse that exact plural folder name (`LS1040`):

```text
Domain/
  Orders/
    Order.cs                       # AggregateRoot<OrderId>
    IOrderRepository.cs            # Single aggregate repository interface
    OrderReference.cs              # Single-file IValueObject beside the root
    OrderTotals.cs                 # Single-file IValueObject beside the root
    OrderLines/                    # Multi-file polymorphic union or child entity concept
      OrderLine.cs
      OrderPhysicalLine.cs
      OrderDigitalLine.cs
    States/
      OrderState.cs                # Abstract IDomainState union
      OrderDraftState.cs           # Sealed case
      OrderConfirmedState.cs       # Sealed case
      OrderRefundedState.cs        # Sealed case
    Events/
      OrderPlacedDomainEvent.cs
      OrderConfirmedDomainEvent.cs
      OrderRefundedDomainEvent.cs
    Exceptions/
      OrderNotFoundDomainException.cs
      OrderRefundExceedsTotalDomainException.cs
  Tax/                             # Module-shared concept used by 2+ aggregates
    TaxPeriod.cs
```

Never create `ValueObjects/`, `Values/`, or `Entities/` folders (`LS2103`). Apply concept folders recursively (`LS1035`): keep single-file value objects directly referenced by the root beside `<Aggregate>.cs`, group indirect sub-value objects with their owning concept folder, keep parent composite value objects beside their nested sub-concept folders, give each polymorphic `abstract record : IValueObject` union its own concept subfolder (at most one union per folder), and avoid 1-file concept folders outside fixed lifecycle folders (`Events/`, `Exceptions/`, `States/`, `Policies/`, `Services/`). Prefix every aggregate-owned type with its root name (`LS1022`). Keep shared Kernel contracts (`AggregateRoot<T>`, `Entity<T>`, `IDomainEvent`, `DomainException`, `Money`) declared once in the Kernel assembly (`LS1026`).

## Aggregate Roots, States, and Value Objects

- **Zero outer dependencies:** Domain references only the .NET BCL, Kernel, and module-owned Domain types (`LS1001`). Never attach JSON or database attributes (`LS2095`), read clocks or randomness directly (`LS1009`, `LS2080`), use `double`/`float` for exact quantities (`LS1008`), or leak persistence versions (`LS2084`) or audit-log collections (`LS2083`).
- **Closed polymorphic unions instead of enums:** Never declare raw C# `enum` types in Domain (`LS1002`), and never expose external non-BCL enums on Domain types or signatures (`LS1038`). Model stateful aggregate lifecycles as an abstract `{Aggregate}State` record with sealed cases (`LS1003`, `LS1004`), cover every sealed case explicitly in switches across every production layer, and throw (for example `UnreachableException`) in any discard arm (`LS1013`). Scalar payload-free closed sets expose a `string Code` property and `FromCode`/`TryFromCode` factory (`LS1025`). Never inspect `.Code` with raw string checks or string literals outside the closed type (`LS1032`).
- **Strategic aggregate boundaries:** Split aggregates rather than adding entity-type discriminators (`*Kind`, `*Type`, `*Role`, `*Category`, `*LegalForm`) that drive refusal guards or sit unused (`LS1036`). Every mutating method on an aggregate root must be reachable from `Application/` or `ModuleApi/` (`LS1039`).
- **Private constructors, value equality, and zero nullability:** Aggregate roots, child entities, and `IValueObject` types expose private constructors with named static factories (`Create`, `From`, `FromCode`) and no public setters or mutable collections (`LS1015`). Model optional state without nullable properties on Domain types (`LS1030`). `IValueObject` records holding collections override `Equals` and `GetHashCode` explicitly and avoid concrete non-record classes without `Equals(object?)` (`LS1031`). Construct aggregate parts only through the aggregate root (`LS1014`), reference other aggregates exclusively by strongly typed version 7 `Guid` identifiers, and never hold an `AggregateRoot` or `IEntity` inside an `IValueObject` (`LS1012`, `LS1016`).
- **Avoid primitive obsession and flag bags:** Wrap format-invariant strings (such as IBAN, email, VAT/KvK number, currency/country code, postal code, phone number, URL/URI, hash/SHA-256, scope, and content/media type) in value objects and keep `Regex` validation out of aggregate roots (`LS1033`). Avoid stored boolean flag bags on value objects (`2+`) and entities or roots (`3+`) (`LS1034`).
- **Cohesion and purity:** Keep aggregate roots within 500 executable lines and 25 public members across partial files (`LS1028`). Avoid procedural static helper classes (`LS1018`) and async methods outside `I*Repository` interfaces (`LS1019`). Keep repository interfaces free of `IQueryable`, sessions, or nested types (`LS1010`, `LS2099`).
- **Domain exceptions and events:** Reject invariant violations with sealed top-level `DomainException` subclasses in flat `Exceptions/` folders ending in `DomainException` and carrying a stable `Code` (`LS1005`, `LS1006`, `LS1024`). Raise sealed immutable `IDomainEvent` classes ending in `DomainEvent` (`LS1007`, `LS2031`).
- **Documentation:** Document every Domain contract type and non-private member with multi-line XML comments (`LS1011`, supported by an automatic CodeFix).
- **Temporal convention:** Never declare bare `System.DateTime` in Domain or Contracts (`LS1029`). Use `DateTimeOffset` for UTC instants named `*At` without a `Utc` suffix (`LS3012`), `DateOnly` for calendar dates named `*Date`, and `TimeOnly` (paired with an explicit IANA timezone value object when needed) for wall-clock times.
- **Provider-agnostic core:** Keep payment processor or vendor brand names out of Domain and Application (`LS2105`); model abstract providers and external IDs instead.
