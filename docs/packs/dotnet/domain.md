# .NET Domain Layer

**Stack:** dotnet
**Concern:** domain

This page states how the Domain layer of a .NET backend looks in C#. It is for developers who place aggregates, value objects, and repositories in `Domain/` folders. A business rule in the wrong layer pulls framework concerns into behavior, so each type stays with the aggregate that owns it.

## Concepts

### What Lives in Domain

Domain folders hold the business model: aggregates with their state records, child entities, value objects, closed sets, money, identifiers, repository interfaces, domain events, refusal exceptions, and pure single-aggregate policies. Identifiers, state records, closed sets, domain events, and refusal exceptions are sealed generated `*.generated.cs` files; the hand-written root file implements each generated `partial void {Act}Body(...)` hook. `Events/`, `Exceptions/`, `States/`, and `Identifiers/` are flat and generated-only with zero subfolders and zero hand-written files, and every complex event, state, or message payload part is a standalone top-level `sealed class` file beside its owner with zero nested types.

Handlers, queries, ports, adapters, and endpoints live in the layers that serve them, and Domain points at the base class library plus product-owned Domain types. Folder structure is a core, non-negotiable contract of the software factory in LiteSpec v7, not a guideline or suggestion, and drift from declared folders, including placing domain exceptions outside their folder or nesting types, is a hard failure.

```csharp
// Modules/Claimwick.Spending/Domain/Expenses/
Expense.cs  Expense.generated.cs  IExpenseRepository.cs  Identifiers/  States/  Entities/  Values/  Policies/  Events/  Exceptions/  UseCases/
```

The Expense aggregate shows the shape: the hand-written root file `{Root}.cs` beside the generated root file and its repository interface, groupings for states, entities, values, policies, events, exceptions, and identifiers, and one folder per use case under `UseCases/`. Each child of `UseCases/` takes the exact PascalCase name of one declared use case of the aggregate and holds `{Root}.{UseCase}.cs` implementing `partial void {Act}Body(...)` plus the inputs only that use case reads, matching `Application/` and `WebApi/` one to one.

An aggregate of 10 or fewer files may omit `UseCases/` and any empty grouping folder. `Facts/`, `Snapshots/`, and `Parts/` are not allowed under a `Domain/` aggregate, and no `Events/Models/` folder sits under an aggregate. `Events/`, `Exceptions/`, `States/`, and `Identifiers/` hold generated files only, flat with zero subfolders, while `Values/` is either flat or one level of PascalCase concept subfolders, never both flat and subfolders in the same aggregate unless the record declares it, and the folder always matches the namespace: flat files declare a namespace ending in `Values` and a file in `Values/{Concept}/` declares a namespace ending in `Values.{Concept}`. Domain reads the rulebook model lookups directly instead of copying rule rows into per-aggregate copies. Application reaches the aggregate through that root and its repository, and through nothing else.

### Aggregates and State Records

An aggregate is one unit of business state that stays consistent and changes in one step. Its root is the single type through which outside code changes it, and every aggregate exposes its lifecycle through one `State` property.

```csharp
// States/PostState.generated.cs (the abstract base, flat and generated-only in States/)
internal abstract record PostState;

// States/PostDraftState.generated.cs (one standalone top-level file per case)
internal sealed record PostDraftState : PostState;

// States/PostPublishedState.generated.cs (one standalone top-level file per case)
internal sealed record PostPublishedState(DateTimeOffset PublishedAt) : PostState;
```

The `State` property rests on an abstract state record with one sealed record per state. The base record lives in the sealed generated file `States/{Root}State.generated.cs`, each case lives in its own standalone top-level file `States/{Root}{Case}State.generated.cs`, and a part a case carries lives in its own standalone top-level file in the same flat `States/` folder as a `sealed class` payload type with `[JsonPropertyName]` and `[JsonInclude]` on its properties, never as a nested type, while the transitions live in `States/{Root}Transitions.generated.cs`.

Base, cases, and payloads each carry `<implements>{aggregateId}#state</implements>` and the transitions carry `<implements>{aggregateId}#transitions</implements>`. Each state record carries that state's own data, such as the publication time above, and kind-specific facts sit on sealed closed-set cases instead of parallel nullable fields on the root. The aggregate methods own the transitions between states. A profile with one current state still defines its hierarchy, so later states have a home.

The root is a sealed class on the project-owned `AggregateRoot<TId>` base, declared partial only so the generated file and the hand-written files form one type. The `aggregate-transition-guards` sync target generates `{Root}.generated.cs` in the aggregate folder, holding typed `data[]` properties, `State` initialized to the creation target, and per-act guard methods that refuse disallowed states with the exact mapped domain exception, call `partial void {Act}Body(...)`, and assign the target state.

The hand-written `{Root}.cs` or `{Root}.{UseCase}.cs` file implements each `Body` hook with the act business logic; no other generated type takes a hand-written companion. The base supplies typed identity with a staged event collection plus protected recording, and nothing else: no timestamps, audit, tenancy, lifecycle, or persistence. The aggregate version exists as persistence metadata, outside what Domain reads or sets, and the root carries a mark naming its aggregate record for the builder link.

The C# compiler does not check that a switch over the hierarchy covers every sealed case. A switch expression carries a discard arm to satisfy warning CS8509, and a sealed case left to that discard arm reaches it at run time. Tests cover the discard path for a case added later, and the sealed set matches the aggregate's declared `states`.

In Claimwick, an expense moves from submitted to approved when `Approve` runs. The method accepts a submitted expense, stores an approved state carrying the approver and the decided time, and raises the approval event.

Child entities live inside their aggregate boundary in `Entities/`, omitted when the aggregate has none. Each child is a sealed class on the project-owned `Entity<TId>`, which gives it typed identity and identity equality, so the child declares its own data and behavior. The root creates, finds, and changes its children through business methods, with construction and mutation internal or private. A child is a design choice inside its aggregate: it appears in code and the glossary, not as a record.

### Closed Sets Without Enums

A closed set is a fixed group of values, such as refund outcomes or merchant roles. Domain models each one as an abstract record with one sealed case record per value, and each case exposes a stable string `Code`.

```csharp
// Values/MerchantRole.generated.cs (sealed generated cases, no hand-written companion)
internal abstract record MerchantRole
{
    public abstract string Code { get; }

    public static MerchantRole FromCode(string code) => code switch
    {
        "owner" => new MerchantOwnerRole(),
        "warehouse-staff" => new MerchantWarehouseStaffRole(),
        _ => throw new MerchantUnsupportedRoleDomainException(code),
    };
}
```

A boundary turns a label into a case through `FromCode` or `TryFromCode(string?, out T?)`, and an unrecognized label becomes a validation failure. Synced hierarchies declare a private parameterless constructor so external subclasses cannot break switch exhaustiveness. The hierarchy lives in `Values/` beside the value objects as a sealed generated file, with one sealed case record per value. A governed `Values/{Concept}/` subfolder holds its file only when the folder is declared or the grouping threshold passes, the file then declares a namespace ending in `Values.{Concept}`, a flat `Values/` file declares a namespace ending in `Values` with no concept suffix, and one aggregate never mixes flat files and concept subfolders unless its record declares that layout.

An enum carries no case data and admits undefined values through a cast, so a case that later gains data lands in its own sealed record instead of growing parallel fields beside the enum. Mutually exclusive profiles become closed hierarchies so invalid combinations cannot be represented. A static class of string or number constants counts as the same shape without its cases and becomes a closed-set hierarchy or a rulebook constant instead, and a closed set that one scalar represents uses a typed value object instead of an enum backing field.

The same set appears at three other layers, and each layer has exactly one form. Domain holds the abstract record base with sealed cases. Application mirrors that union in its results. Transport uses a polymorphic `oneOf` model, or a string `enum` for a label-only set. Persistence keeps one stable string discriminator per case. A transport `enum` fits one situation: every case carries no data, and the labels form the complete contract. A set where any case carries data crosses the boundary as a polymorphic model instead, and a transport label turns back into its record case in Application before reaching a Domain method.

Callers branch on the case type with a `switch` expression. A case that carries data exposes it directly instead of through a separate nullable field. The discard arm sits after every sealed case has its own arm, handling a value outside the sealed set. Round-trip tests cover every case without data and catch a renamed code or a missing label.

### Identities, Money, and Repositories

Each aggregate identity is a sealed generated small struct over one version 7 `Guid` in `Domain/{Aggregates}/Identifiers/{Root}Id.generated.cs`, or in `Contracts/{Aggregates}/{Root}Id.generated.cs` when another module carries it. The caller creates the value through the generated `New()` or `From(...)` factory and passes it in, and the struct turns away empty values in every factory. It implements `ITypedId` and `IParsable<TId>`, declares a private constructor, refuses `Guid.Empty` in every factory, and annotates `TryParse` with `[NotNullWhen(true)]` and `[MaybeNullWhen(false)]`. `Parse` follows the .NET parsing contract for malformed text, while `From` applies the empty-identity rule. No hand-written identifier file and no business identifier in the Kernel sits beside the generated file.

One UUID text form travels every boundary: the typed identifier in Domain and Application, UUID text through `IParsable<TId>` on routes and queries, a UUID string in JSON through a WebApi converter, `type: string` with `format: uuid` in OpenAPI through a schema transformer, native UUID identity plus explicit typed-identifier mapping in Marten, and `string` from OpenAPI in generated TypeScript clients. One converter factory restricted to `ITypedId` implementations serves WebApi, and the OpenAPI transformer applies the same restriction.

An aggregate points at another aggregate through a property typed as that aggregate's typed identifier. A property typed as the other root or entity would load one aggregate's data through another, joining two consistency boundaries and their storage. Each aggregate stays loadable on its own.

Clocks, randomness, and fresh identifiers arrive as arguments. `DateTime`, `DateTimeOffset`, `TimeProvider`, `Random`, `RandomNumberGenerator`, `Guid.NewGuid`, and `Guid.CreateVersion7` return a fresh value on every call, so a Domain method that reads one runs differently on each run and resists fixed-value tests. Receiving each value as an argument keeps every Domain call a pure function of its inputs, and the Application layer obtains each value through the port it owns.

Money is one shared value object with a decimal amount and an ISO 4217 currency code. It serializes with a string amount, as `{ "amount": "12.50", "currency": "EUR" }`, so readers parse it as decimal text. The owning module record defines the supported currencies, scale, rounding, sign rules, and cross-currency arithmetic, and Infrastructure maps that precision explicitly. A use case fixed to one currency accepts an amount alone while stating that currency in its record. Rates applied to money and quantities compared for exact equality stay decimal as well, since binary floating point renders most decimal fractions approximately.

Each aggregate root gets one repository interface that loads and stages that aggregate. The interface exposes aggregate and Domain types for its root, with a throwing `GetByIdAsync` for a load that has to succeed, a nullable `FindBy...Async` for lookups where absence is normal, `void Store` to stage a save, `void Remove` to stage a removal, and `EraseWorkspaceAsync` where the aggregate is tenant scoped. A flow that finds a record or creates it is two use cases, and the boundary owning the flow chooses between them. The repository is the write side: queries read through Application read models, and the command pipeline owns the commit.

### Value Objects and Domain Services

A value object is an immutable C# `sealed class` or record with no base type. Comparison by complete value lets two instances with the same data stand in for each other. Creation runs through a named static method, so every construction path passes the validation the type declares, and the type exposes no setter and no implicit conversion. A generated value type uses an explicit constructor with `{ get; init; }` properties and no primary constructor, and it lives either flat in `Values/` with a namespace ending in `Values` or in one level of declared PascalCase concept subfolders under `Values/` with a namespace ending in `Values.{Concept}`, never mixed in one aggregate unless the record declares it.

```csharp
internal sealed record PostTitle
{
    private PostTitle(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static PostTitle Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new PostTitleRequiredDomainException();
        }

        if (value.Length > 200)
        {
            throw new PostTitleExceedsMaximumLengthDomainException(value.Length);
        }

        return new PostTitle(value);
    }

    public override string ToString() => Value;
}
```

A post title validates at creation: empty text and text past 200 characters each throw their own exception. Related primitives and paired nullable fields group into one immutable value object in `Values/`, and single-value checks become methods or factories on that value object. A value object holding a collection compares by content with a matching hash for its declared ordering rule, copies incoming collections, and returns read-only views. When order is not part of the value, creation normalizes the values to the documented comparison order before storing them.

An aggregate constructor takes 6 to 8 cohesive domain concepts at most, and a root method takes 3 to 4 parameters at most: identity, one nested value-object input when more than 3 concepts are needed, a compact shared context object when one applies, and timestamp values. A flat input type past 6 fields decomposes into nested value objects.

Some calculations span concepts with no natural aggregate owner, such as pricing an order from its lines. A rare stateless domain service in the module's `Domain/Services/` folder holds that calculation with no persistence, messaging, logging, clock, authorization, or provider call. The service accepts and returns Domain values and carries a mark naming the rule it computes. Application invokes the service and passes its plain Domain result into a root method as an input; the aggregate root never constructs the service and never calls it inside its own method.

A module holds at most 5 such services, each flat as `{Concept}DomainService.cs` with at most 3 Domain-only dependencies, no `I*Repository` or `Ports/` dependency, at most 150 lines, at most 3 public methods, no `static` member, and no stacked `*ServiceDomainService` name. Cross-aggregate reporting and query shaping live in Application read models instead of Domain.

Each behavior has one home: an invariant of one aggregate lives on its root, in its `Values/`, or in a pure rule type in its `Policies/` folder named `{Root}{Concept}Policy.cs`; an act of one use case lives in `UseCases/{UseCase}/`; a rare stateless calculation spanning aggregates lives in `Domain/Services/`; a dated static constant lives in `Domain/Rulebooks/` or in a top-level `Rulebooks/` model where `rule-tables` generates `TryFind(key, role, DateOnly asOf)`, `EffectiveOn(DateOnly asOf)`, and `RefersTo` chain lookups with no interfaces and no dependency injection.

```csharp
// Domain/Services/OrderPricingDomainService.cs
internal sealed class OrderPricingDomainService
{
    public Money CalculateTotal(
        IReadOnlyList<OrderLine> lines,
        Currency currency)
    {
        return lines.Aggregate(
            Money.Zero(currency),
            (total, line) => total.Add(line.Subtotal));
    }
}
```

### Shared Contracts and File Shape

Every module raises events, throws domain exceptions, and identifies aggregates, so the shared kernel Domain folder declares those contracts a single time: `IDomainEvent`, `DomainException`, `ITypedId`, `Entity<TId>`, `IAggregateRoot`, and `AggregateRoot<TId>`. `DomainException` takes the message in its constructor and declares `Code` abstract. Each refusal exception is a sealed generated non-partial class that carries its refusal `Code` directly, with no hand-written partial companion and no constructor-shape setting. Every `DomainException` subclass exists only as a top-level, non-partial, `sealed class` generated file in `Domain/{Aggregate}/Exceptions/{Root}{Refusal}DomainException.generated.cs`, and `Exceptions/` is flat and generated-only with zero subfolders, zero hand-written exception files, and zero nested or inline `*DomainException` classes inside aggregates, builders, services, value objects, or transitions. `LS1006` and `ClosedFolderDomainChecks` enforce this contract.

Generic handling constrains its parameters with `IAggregateRoot`. `DrainDomainEvents` is event-delivery mechanics: the outbox harvester drains the staged events into the same commit as the aggregate change, and the persistence serializer excludes `StagedDomainEvents` by name so pending events never enter the stored document. A C# file with zero type declarations is forbidden in a claimed layer: `dotnet build` reports `LS3011` at Error severity and `litespec check` reports `comment-only-file`, except for `AssemblyInfo.cs`, `GlobalUsings.cs`, and assembly-attribute-only files, so a comment-only file never stands in for a type.

A root grows with every business action it owns. A root past the budget of 500 executable lines or 25 public members summed across its partial files splits into one folder per use case under `UseCases/`, holding `{Root}.{UseCase}.cs` with the `partial void {Act}Body(...)` implementation, the action inputs, and its private rules. In Claimwick, the expense root keeps its identity and state in `Expense.cs`, its submission factory and allocation rules in `UseCases/SubmitExpense/Expense.SubmitExpense.cs`, and its approval in `UseCases/ApproveExpense/Expense.ApproveExpense.cs`. Each folder name is the declared use case in PascalCase, so `Domain/Expenses/UseCases/ApproveExpense/` mirrors `Application/UseCases/Expenses/ApproveExpense/` and `WebApi/Expenses/ApproveExpense/`, and the action rules stay private to the root.

## Standards

### Keep Domain Free of Outer-Layer Concerns

**ID:** `litespec/packs/dotnet/domain#keep-domain-free-of-outer-layer-concerns`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST reference only the .NET base class library and product-owned Domain types.

**Rationale:** Business behavior stays testable while it points at the base library and product-owned types. A persistence or web reference inside Domain ties each rule to a framework release, so a provider change reaches behavior it has nothing to do with. Infrastructure registers persisted discriminators and mappings, which leaves Domain free of serialization attributes. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** In Claimwick, the expense aggregate compiles against money, typed identifiers, and its own parts, with the Marten serializer and its converters registered in Infrastructure.

**Checked by:** `dotnet build` reports `LS1001` for Domain code naming a type outside the allowed set: an allowed base class library namespace, a same-module Domain or Kernel type, a generated LiteSpec mark, a Contracts value type or refusal, or a rulebook model type. Naming an outer-layer type or another external namespace, such as `System.IO`, reports `LS1001` as well.

### Construct Aggregate Parts Only Inside the Root

**ID:** `litespec/packs/dotnet/domain#construct-aggregate-parts-only-inside-the-root`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** A file outside an aggregate's `Domain/` folder MUST NOT construct a type from that folder other than immutable `Domain/Values/*` `sealed class` or record value types, the input types of the root's public methods and of the public methods of the module's domain services, typed identifiers, and the types the interfaces its class implements name in their member signatures (a repository building the query result its Domain interface returns, an adapter building the result its port returns), a repository constructing the not-found refusal from its own aggregate's `Exceptions/` folder, a domain service in `Domain/Services/` constructing a value or a refusal of an aggregate and never its root or an entity, and an Application handler, validator, or context loader throwing a `DomainException` subclass, and no `Domain/Services/Models/` folder supplies an input type.

**Rationale:** The root factories and methods form the single entry point to the aggregate. Application parsers, mappings, and handlers may construct immutable `Domain/Values/*` `sealed class` or record value types (alongside method input types and typed identifiers) so typed values cross into Domain cleanly, while `Domain/Entities/*`, mutable classes, and `AggregateRoot` subclasses remain strictly inside Domain.

A `DomainException` throw is a refusal, not aggregate construction, so an Application handler, validator, or context loader may throw the sealed generated refusal its rule names, and a repository may throw its aggregate not-found refusal. A domain service holding a rule that spans aggregates returns the values it computes and throws the rule's refusal, so a query handler refuses through it rather than through any refusal factory on the root. This provision binds `litespec/core/backend-domain#reach-an-aggregate-only-through-its-root` for .NET.

**Example:** In the Claimwick product, the submit-expense parser or mapping may construct immutable `Domain/Values/*` value objects to pass into `Expense.Submit`, while constructing no `ExpenseLine` child entity under `Domain/Entities/` and no `AggregateRoot`. The approve-expense validator may throw `ExpenseNotSubmittedDomainException` when its precondition fails before the handler calls the root.

**Checked by:** `dotnet build` reports `LS1014` for a file outside an aggregate's `Domain/` folder that constructs a `Domain/Entities/*` entity, an `AggregateRoot`, or any other non-input aggregate type outside immutable `Domain/Values/*` `sealed class` or record value types, root and service method inputs, typed identifiers, interface signature types, values or refusals constructed by a `Domain/Services/` domain service, a repository not-found refusal, and a `DomainException` throw from an Application handler, validator, or context loader.

### Mark Each State-Changing Root Method with Its Use Case

**ID:** `litespec/packs/dotnet/domain#mark-each-state-changing-root-method-with-its-use-case`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** A root method that changes state MUST carry at least one `<implements>` mark naming a use case whose act the method performs.

**Rationale:** The `<implements>` mark is the XML documentation tag tying a method to the use case act it performs. The builder and the analyzer read the same link from it. A reading or private method performs no act and carries no use-case mark. One canonical act several use cases share carries one mark per use case. This provision binds `litespec/core/backend-domain#give-each-use-case-its-own-act` for .NET.

**Example:** The generated root method carries the marks and calls the hand-written hook; the generated guard assigns the target state after the hook returns.

```csharp
// Expense.generated.cs (generated act method)
/// <implements>use-case/spending.approve-expense</implements>
public void Approve(ApproverId approverId, DateTimeOffset decidedAt)
{
    if (State is not ExpenseSubmittedState)
    {
        throw new ExpenseNotSubmittedDomainException(Id);
    }

    ApproveBody(approverId, decidedAt);
}

// UseCases/ApproveExpense/Expense.ApproveExpense.cs (hand-written hook)
internal sealed partial class Expense
{
    internal partial void ApproveBody(ApproverId approverId, DateTimeOffset decidedAt)
    {
        RaiseDomainEvent(new ExpenseApprovedDomainEvent(Id, approverId, decidedAt));
    }
}
```

**Checked by:** `dotnet build` reports `LS5003` for a state-changing root method carrying no `<implements>` mark, and `litespec check` reports `mark-unknown` for a mark naming no use case.

### Model Child Entities as Sealed Classes

**ID:** `litespec/packs/dotnet/domain#model-child-entities-as-sealed-classes`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** A child entity MUST be a sealed class deriving from the project-owned `Entity<TId>`, with no public setter, mutating method, or constructor.

**Rationale:** The project-owned `Entity<TId>` base gives the child typed identity and identity equality, so the child declares its own data and behavior. The root creates, finds, and changes its children through business methods, and a child exposes no mutable state outside the root. Construction and mutation stay internal or private, so the root alone reaches them. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:**

```csharp
internal sealed class OrderLine : Entity<OrderLineId>
{
    internal OrderLine(OrderLineId id, ProductId product, int quantity, Money price)
        : base(id)
    {
        Product = product;
        Quantity = quantity;
        Price = price;
    }

    public ProductId Product { get; }

    public int Quantity { get; private set; }

    public Money Price { get; }

    internal void ChangeQuantity(int quantity)
    {
        Quantity = quantity;
    }
}
```

`Order.AddLine` creates the line, and `Order.ChangeLineQuantity` checks its invariant before calling `ChangeQuantity`.

**Checked by:** `dotnet build` reports `LS1015` for a public setter, a public constructor, or a mutable public collection on a non-root type of an aggregate, and for a public or internal setter, a public constructor, or a mutable public or internal collection on the aggregate root.

### Implement Domain Services as Stateless Classes

**ID:** `litespec/packs/dotnet/domain#implement-domain-services-as-stateless-classes`

**Strength:** required

**Applies to:** artifact: value-object

**Statement:** A domain service MUST be a rare stateless sealed class named `{Concept}DomainService` flat in the module's `Domain/Services/` folder, holding only a calculation that spans aggregates with no owning aggregate and accepting and returning Domain values only.

**Rationale:** A calculation with no natural aggregate owner still belongs somewhere explicit. The stateless service holds that calculation apart from aggregates, with no persistence, messaging, logging, clock, authorization, or provider call. A calculation one aggregate owns stays in that aggregate root or in a `{Root}{Concept}Policy.cs` file in its `Policies/` folder instead.

The caps are at most 5 services per module, at most 3 Domain-only dependencies with no repository or port dependency, at most 150 lines, at most 3 public methods, no static member, no stacked service suffix name, and no Models folder or concept subfolder under `Domain/Services/`. A service past any cap belongs in Application or in an aggregate instead. The service carries a mark naming its rule, and the builder links it to the rule it computes. Application invokes the service and passes its plain Domain result into a root method; the aggregate root never constructs the service and never calls it inside its own method. This provision binds `litespec/core/backend-domain#use-stateless-domain-services-for-ownerless-rules` for .NET.

**Example:** An order pricing service in `Domain/Services/` takes the lines and returns the total. Application invokes the service, then passes the returned `Money` into `Order.ConfirmPrice` as an input; the order root never calls the service. The service itself holds no repository, clock, logger, or provider client, and returns no order line.

**Checked by:** `dotnet build` reports `LS1023` for a domain service that is stateful, takes or returns non-Domain values, calls persistence, messaging, logging, clock, authorization, or a provider, takes an `I*Repository` or `Ports/` dependency, declares a `static` member, is named `*ServiceDomainService`, sits in `Domain/Services/Models/` or a concept subfolder, or passes the caps of 5 services per module, 3 Domain-only dependencies, 150 lines, or 3 public methods, and `LS1020` for a domain service constructed or called inside a root method.

### Keep Static Helper Classes Out of Domain

**ID:** `litespec/packs/dotnet/domain#keep-static-helper-classes-out-of-domain`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST hold no class whose declared members are all static, whether a `static class` or a class that declares only static members, unless every member is an extension method.

**Rationale:** A procedural `static class` in Domain hides a concept that needs a home: a single-value check belongs on its value object, a constant bag belongs in a closed set or a rulebook constant, and a multi-concept rule belongs in a `Domain/Services/` service. An extension-method class adds no state and only adapts an existing type at its boundary, so it stays the one allowed form. A class that only gains a constructor around the same static members is the same procedural helper, so it counts too: a service class carries its rule in instance methods. This provision binds `litespec/core/backend-domain#use-stateless-domain-services-for-ownerless-rules` for .NET.

**Example:** In Claimwick, the receipt total check lives as a method on the `Money` value object in `Values/`, the receipt categorization rule lives as a stateless sealed class in `Domain/Services/`, and a `Money` formatting helper lives as an extension-method class that only adapts it for display.

**Checked by:** `dotnet build` reports `LS1018` for a class in Domain whose declared members, constructors and nested types aside, are all static, unless they are all extension methods or the class derives from another type, and `LS1020` for a `new` of a stateless class declared in the project's own source, in Domain or Application, that only calls a procedure on it.

### Keep Dummy Pass-Through Overloads Out of Aggregate Roots

**ID:** `litespec/packs/dotnet/domain#keep-dummy-pass-through-overloads-out-of-aggregate-roots`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** An aggregate root MUST NOT declare a public dummy pass-through overload that only forwards to another overload by casting or wrapping an argument, or declare a public method that takes a type from an Application namespace.

**Rationale:** Adding a pass-through overload on an aggregate root to adapt an Application shape or wrap a value object duplicates the root's entry surface and couples Domain to Application conventions. Callers construct the required immutable Domain value records or method inputs in Application parsers or mappings and invoke the single canonical root method directly.

**Example:** In Claimwick, `Expense.Submit` exposes one canonical method taking Domain value inputs, rather than adding a second overload that wraps raw strings or takes an Application command type only to forward to the real act.

**Checked by:** `dotnet build` reports `LS1027` for an aggregate root declaring a public pass-through overload that forwards by casting or wrapping an argument, or declaring a public method whose signature names an Application type.

### Keep Asynchronous Reads Out of Domain

**ID:** `litespec/packs/dotnet/domain#keep-asynchronous-reads-out-of-domain`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST declare asynchronous members only on a repository interface or on a type implementing one.

**Rationale:** A `Task`, `ValueTask`, or `IAsyncEnumerable` return, or an `async` method, performs input and output that the caller cannot see in the signature. Domain behavior stays a pure function of its arguments, so only the repository boundary that loads and stages aggregates declares asynchronous members. Application obtains time, randomness, and fresh identifiers through its own ports and passes each value into Domain as an argument. This provision binds `litespec/core/backend-domain#pass-nondeterministic-values-into-domain` for .NET.

**Example:** In Claimwick, `Expense.Submit` takes the submitted time as an argument and returns the built expense with no task in its signature, while `IExpenseRepository.GetByIdAsync` declares the one asynchronous load the handler awaits before calling the root.

**Checked by:** `dotnet build` reports `LS1019` for a Domain method that returns `Task`, `Task<T>`, `ValueTask`, `ValueTask<T>`, or `IAsyncEnumerable<T>`, or is marked `async`, unless it is declared on an interface named `I*Repository` or implemented from one.

### Identify an Aggregate Root by Its Mark and State Record

**ID:** `litespec/packs/dotnet/domain#identify-an-aggregate-root-by-its-mark-and-state-record`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** The .NET stack reader MUST identify an aggregate root only from a type that carries both an `<implements>` mark naming its aggregate record and a `State` property whose type is the aggregate abstract state record.

**Rationale:** A mark alone matches a type with no lifecycle, and a state record alone matches a type no record names. Both together name the root the record declares and the lifecycle that root guards. The base type decides nothing here: a root on the shared `AggregateRoot<TId>` base and a root on a product-owned base each read as a root when both signals stand.

**Example:** In the library product, `Loan` carries `<implements>aggregate/lending.loan</implements>` and a `State` property of type `LoanState`, so the reader reads `Loan` as the root of `aggregate/lending.loan` with its marked methods as acts. The same mark without a `State` property reads as no root, and the same state record without the mark reads as no root.

**Reviewed for:** Does the reader read a type as an aggregate root only where both its aggregate mark and its state record stand? Compare marked types with and without a `State` property in the reader output.

### Model Every Aggregate Lifecycle with State Records

**ID:** `litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records`

**Strength:** required

**Applies to:** artifact: state-record

**Statement:** An aggregate MUST expose its lifecycle only through one `State` property backed by an abstract `{Aggregate}State` record in `States/{Root}State.generated.cs` with one sealed per-state record in its own standalone top-level file `States/{Root}{Case}State.generated.cs`, standalone top-level `sealed class` payload files for the parts a case carries in the same flat generated-only `States/` folder, and the sealed generated `States/{Root}Transitions.generated.cs` file, with zero subfolders, zero hand-written files, and zero nested types in `States/`.

**Rationale:** An enum, a status string, a boolean flag, a parallel nullable field, or a computed state carries no state-specific data such as a publication time. State records hold each state's data where it belongs, and aggregate methods own the transitions between them. A one-state aggregate still defines its hierarchy, so later states have a home. The sealed set matches the aggregate's declared `states`, which is the link the builder follows. Base, cases, and payloads carry `<implements>{aggregateId}#state</implements>` and the transitions carry `<implements>{aggregateId}#transitions</implements>`, and a payload part is a standalone `sealed class` with an explicit constructor and `{ get; init; }` properties marked with `[JsonPropertyName]` and `[JsonInclude]`, never a nested type. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:**

```csharp
// States/PostState.generated.cs (the abstract base)
internal abstract record PostState;

// States/PostDraftState.generated.cs (one standalone top-level file per case)
internal sealed record PostDraftState : PostState;

// States/PostPublishedState.generated.cs (one standalone top-level file per case)
internal sealed record PostPublishedState(
    DateTimeOffset PublishedAt) : PostState;
```

A profile with one current state still defines its hierarchy split across its sealed generated state files:

```csharp
// States/ProfileState.generated.cs (the abstract base)
internal abstract record ProfileState;

// States/ProfileActiveState.generated.cs (one standalone top-level file per case)
internal sealed record ProfileActiveState : ProfileState;
```

**Checked by:** `dotnet build` reports `LS1003` for an aggregate with no `State` property, `LS1004` for a state case left unsealed, and `LS1013` for a switch that leaves a sealed state case to its discard arm, and `litespec check` reports `aggregate-state-drift` (level S) for a declared aggregate state with no matching sealed state record, or a sealed state record no declared state names, and `code-placement-drift` for a subfolder, a hand-written file, or a nested type under `States/`.

### Model Every Closed Set of Domain Values Without Enums

**ID:** `litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums`

**Strength:** required

**Applies to:** artifact: value-object

**Statement:** Domain code MUST model every closed set as a sealed generated abstract record base with sealed cases in `Values/{Root}{Concept}.generated.cs` flat with a namespace ending in `Values`, or in `Values/{Concept}/{Root}{Concept}.generated.cs` in a governed declared concept subfolder with a namespace ending in `Values.{Concept}`, exposing one stable `Code` and converting labels through `FromCode`, and never mixing flat files and concept subfolders in one aggregate unless the record declares that layout.

**Rationale:** An enum is a named integer, so it carries no case data and admits undefined values through a cast. When a case later gains data, the enum grows parallel fields. A record hierarchy carries each case's data in its own sealed record instead. A boundary turns a label into a case through `FromCode` instead of `ToString`, which turns an unrecognized label into a validation failure rather than a silent default. Tests cover the discard path for a case added later. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:**

```csharp
// Values/MerchantRole.generated.cs (sealed generated closed set)
internal abstract record MerchantRole
{
    public abstract string Code { get; }

    public static MerchantRole FromCode(string code) => code switch
    {
        "owner" => new MerchantOwnerRole(),
        "warehouse-staff" => new MerchantWarehouseStaffRole(),
        _ => throw new MerchantUnsupportedRoleDomainException(code),
    };
}

internal sealed record MerchantOwnerRole : MerchantRole
{
    public override string Code => "owner";
}

internal sealed record MerchantWarehouseStaffRole : MerchantRole
{
    public override string Code => "warehouse-staff";
}
```

Callers branch on the case type with a `switch` expression. A case that carries data exposes it directly instead of through a separate nullable field. The discard arm sits after every sealed case has its own arm, handling a value outside the sealed set. Round-trip tests cover every case without data and catch a renamed code or a missing label:

```csharp
[Theory]
[MemberData(nameof(AllRoles))]
public void FromCode_round_trips_every_case(MerchantRole role)
{
    Assert.Equal(role, MerchantRole.FromCode(role.Code));
}
```

**Checked by:** `dotnet build` reports `LS1002` for an enum declared in Domain, `LS1013` for a switch that leaves a sealed case to its discard arm, `LS1025` for an abstract closed-set record with no string `Code` property or no `FromCode` or `TryFromCode` factory, and `LS2041` for a closed-set `Code` compared to a string literal or a refusal exception returning a raw string literal.

### Use Strongly Typed Version 7 Identifiers

**ID:** `litespec/packs/dotnet/domain#use-strongly-typed-version-7-identifiers`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** An aggregate identity MUST be a sealed generated `readonly record struct` wrapping one version 7 `Guid` in `Domain/{Aggregates}/Identifiers/{Root}Id.generated.cs` in the flat generated-only `Identifiers/` folder with zero subfolders and zero hand-written files, or in `Contracts/{Aggregates}/{Root}Id.generated.cs` when another module carries it, implementing `ITypedId` and `IParsable<TId>` with a private constructor and a `Guid.Empty` guard in every factory, declaring no implicit conversion, primitive alias, or public parameterless creation path.

**Rationale:** A bare `Guid` parameter accepts any identifier, including an empty one and one meant for another aggregate. The typed struct turns away `Guid.Empty` and the struct default in every factory, and a misplaced identifier fails at the boundary. New values arrive from the caller: a factory takes its identifier as an argument, and a method that needs several takes a generator. Domain reads no clock and calls no static source of time or randomness, which keeps business behavior deterministic and testable. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:**

```csharp
// Identifiers/PostId.generated.cs (sealed generated identifier, no hand-written companion)
/// <summary>The identifier of a post.</summary>
internal readonly record struct PostId : ITypedId, IParsable<PostId>
{
    private PostId(Guid value)
    {
        Value = value;
    }

    /// <summary>The underlying version 7 Guid.</summary>
    public Guid Value { get; }

    /// <summary>Creates an identifier from its underlying value.</summary>
    public static PostId From(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new PostIdentityRequiredDomainException();
        }

        return new PostId(value);
    }

    /// <summary>Parses identifier text.</summary>
    public static PostId Parse(string value, IFormatProvider? provider) =>
        From(Guid.Parse(value));

    /// <summary>Parses identifier text without throwing.</summary>
    public static bool TryParse(
        string? value,
        IFormatProvider? provider,
        out PostId result)
    {
        if (Guid.TryParse(value, out var parsed) && parsed != Guid.Empty)
        {
            result = new PostId(parsed);
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>Returns the underlying Guid as text.</summary>
    public override string ToString() => Value.ToString();
}
```

The `IParsable<TId>` implementation supports Minimal API route and query binding: `Parse` follows the .NET parsing contract for malformed text, while `From` applies the domain empty-identity rule. When two callers generate the same value, persistence turns away the duplicate key on the same path as any other write conflict. The sealed generated struct carries a `New()` factory for a fresh version 7 identifier, so endpoints call `PostId.New()` while Domain code hand-writes no `Guid.CreateVersion7` call, which `LS1009` reports in Domain. `LS1011` reports a missing XML doc comment on a public member as an error, so each member above carries its summary.

**Checked by:** `dotnet build` reports `LS1012` for an `Id` struct outside the strongly typed form or a raw `Guid` as an aggregate identity, `LS1009` for a hand-written fresh-identifier read in Domain, and `LS1011` for a public member with no XML doc comment.

### Reference Other Aggregates by Typed Identifier

**ID:** `litespec/packs/dotnet/domain#reference-other-aggregates-by-typed-identifier`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** An aggregate MUST reference another aggregate only through a property typed as its typed identifier, never through a property typed as its root or entity.

**Rationale:** An object reference between aggregates loads one aggregate's data through another, which joins their consistency boundaries and their storage. A property typed as the other aggregate's typed identifier keeps each aggregate loadable on its own. This provision binds `litespec/core/backend-domain#reference-other-aggregates-by-id` for .NET.

**Example:** In the Claimwick product, an expense holds the submitting employee as `EmployeeId`, not as an `Employee` object. Application loads the employee through its own repository when a command needs both sides.

**Checked by:** `dotnet build` reports `LS1016` for a property of one aggregate whose type is another aggregate's root or entity.

### Offer a Non-Throwing Parse on Validated Value Types

**ID:** `litespec/packs/dotnet/domain#offer-a-non-throwing-parse-on-validated-value-types`

**Strength:** required

**Applies to:** artifact: value-object

**Statement:** A typed identifier or value type whose constructor throws on invalid input MUST offer a static `TryParse` that returns false instead of throwing.

**Rationale:** A serializer and an API boundary meet invalid input as a normal case: a malformed identifier in a route, an empty value in a stored payload. When the single way in is a throwing constructor, the boundary answers a server fault for a caller mistake, and a serializer that calls no constructor rebuilds the value empty without saying so. A `TryParse` lets the boundary turn the input away with a 400 and lets a converter fail loudly on a value it reads.

**Example:** In the Claimwick product, `ExpenseId` throws on an empty `Guid` and offers `ExpenseId.TryParse(string? text, out ExpenseId id)`. The route binding calls `TryParse` and answers 400 for `/expenses/not-an-id`; the JSON converter calls it and fails the read for a stored empty value.

**Checked by:** `dotnet build` reports `LS1017` for a Domain struct whose constructor throws and which declares no non-throwing parse.

### Keep Clock Reads and Random Values Out of Domain

**ID:** `litespec/packs/dotnet/domain#keep-clock-reads-and-random-values-out-of-domain`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Domain code MUST NOT read a clock, a random source, or a new `Guid`, so every such value arrives as an argument.

**Rationale:** Each of `DateTime`, `DateTimeOffset`, `TimeProvider`, `Random`, `RandomNumberGenerator`, `Guid.NewGuid`, and `Guid.CreateVersion7` returns a different value on every call. A Domain method that reads one runs differently on each run and resists fixed-value tests. Receiving each value as an argument keeps every Domain call a pure function of its inputs, and the Application layer obtains each value through the port it owns. This provision binds `litespec/core/backend-domain#pass-nondeterministic-values-into-domain` for .NET.

**Example:**

```csharp
// The rule reads the clock itself.
public void Publish() => PublishedAt = DateTimeOffset.UtcNow;

// The caller passes the time in.
public void Publish(DateTimeOffset publishedAt) => PublishedAt = publishedAt;
```

**Checked by:** `dotnet build` reports `LS1009` for a clock, randomness, or identifier read in Domain.

### Keep Double and Float Out of Exact Quantities

**ID:** `litespec/packs/dotnet/domain#keep-double-and-float-out-of-exact-quantities`

**Strength:** required

**Applies to:** artifact: value-object

**Statement:** Domain code MUST NOT declare a `double` or `float` for a monetary amount, a rate applied to one, or a quantity compared for exact equality.

**Rationale:** `double` and `float` render most decimal fractions approximately, so two amounts that read as equal compare as different. The shared `Money` object holds a `decimal`, and a rate applied to a `Money` amount is a `decimal` too. The analyzer reports the Domain declaration that breaks this form. This provision binds `litespec/core/backend-domain#keep-binary-floating-point-out-of-exact-quantities` for .NET.

**Example:**

```csharp
// A rate applied to a Money amount is a decimal.
public Money ApplyRate(decimal rate) => Create(Amount * rate, Currency);
```

**Checked by:** `dotnet build` reports `LS1008` for a `double` or `float` type in Domain.

### Keep Repository Interfaces in Domain

**ID:** `litespec/packs/dotnet/domain#keep-repository-interfaces-in-domain`

**Strength:** required

**Applies to:** artifact: repository

**Statement:** A repository interface MUST expose only aggregate and Domain types for exactly one aggregate root, without `IQueryable`, a session, or a generic CRUD surface.

**Rationale:** One repository per aggregate keeps the write boundary aligned with the consistency boundary: the interface loads and stages complete aggregates of its own type, and nothing else. `GetByIdAsync` throws `{Aggregate}NotFoundException` for a load that has to succeed, which frees handlers from repeating null checks, while a nullable `FindBy...Async` stays reserved for lookups where absence is normal. `void Store` stages a save and `void Remove` stages a removal, with `EraseWorkspaceAsync` where the aggregate is tenant scoped. `IQueryable`, sessions, and generic CRUD surfaces would leak query shaping and provider behavior into Domain, so the interface exposes none of them. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:**

```csharp
internal interface IPostRepository
{
    Task<Post> GetByIdAsync(
        PostId id,
        CancellationToken cancellationToken);

    void Store(Post post);

    void Remove(Post post);
}
```

In the example, `GetByIdAsync` returns the loaded `Post` and throws `PostNotFoundDomainException` when the identity has no aggregate. The Infrastructure implementation throws that exception, and the command pipeline owns the commit. `Store` stages a save and `Remove` stages a removal through the selected provider implementation.

```csharp
// Infrastructure/Persistence/Posts/PostRepository.generated.cs (sealed generated repository)
internal sealed class PostRepository : IPostRepository
{
    public async Task<Post> GetByIdAsync(PostId id, CancellationToken cancellationToken)
    {
        var post = await session.LoadAsync<Post>(id, cancellationToken);
        return post ?? throw new PostNotFoundDomainException();
    }
}
```

**Checked by:** `dotnet build` reports `LS1010` for a repository interface exposing a query surface.

### Raise Immutable Domain Facts

**ID:** `litespec/packs/dotnet/domain#raise-immutable-domain-facts`

**Strength:** required

**Applies to:** artifact: domain-event

**Statement:** A domain event MUST be an internal sealed non-partial generated immutable `sealed class` named `{Root}{Fact}DomainEvent` in `Events/{Root}{Fact}DomainEvent.generated.cs`, implementing `IDomainEvent` with an explicit constructor assigning every property, documented `{ get; init; }` properties, and no primary constructor, carrying business data only and one mark naming its domain-event record, in the flat generated-only `Events/` folder with zero subfolders, zero hand-written files, and no `Events/Models/` subfolder, with each complex payload part as its own standalone top-level `sealed class` file beside its event carrying `<implements>{domainEventId}#payload</implements>` and zero nested types in any event or payload file.

**Rationale:** The `{Root}{Fact}DomainEvent` name tells a reader which aggregate raised the fact without opening the file. Module-project Domain types are internal: `dotnet build` reports `LS2028` for an effectively public type in a module project outside the entry type and the Contracts files, so aggregates, domain events, repository interfaces, and exceptions stay internal.

The event carries business data: the typed identifiers and the values its reactions need. It carries no aggregate, session, service, mutable collection, or exception, because a mutable payload lets a reaction observe state that changed after the fact. A payload part stands alone beside its event so the trace reader, the shape checks, and a reviewer each reach it on its own file and mark instead of through a nested type the event file hides. Envelope identity, such as message and causation identity, lives on the published integration event that carries the fact outside the process. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** In Claimwick, `ExpenseApprovedDomainEvent` carries the expense identifier, the approver, the amount, and the decided time. Only the expense root raises it, through `RaiseDomainEvent` on the shared base:

```csharp
// Events/ExpenseApprovedDomainEvent.generated.cs (flat and generated-only in Events/)
/// <summary>Records that an expense was approved.</summary>
/// <implements>domain-event/spending.expense-approved</implements>
internal sealed class ExpenseApprovedDomainEvent : IDomainEvent
{
    /// <summary>Creates a new <see cref="ExpenseApprovedDomainEvent"/>.</summary>
    /// <param name="expenseId">The approved expense.</param>
    /// <param name="approverId">The employee who approved the expense.</param>
    /// <param name="amount">The approved amount.</param>
    /// <param name="decidedAt">The time the approval was decided.</param>
    public ExpenseApprovedDomainEvent(
        ExpenseId expenseId,
        ApproverId approverId,
        Money amount,
        DateTimeOffset decidedAt)
    {
        ExpenseId = expenseId;
        ApproverId = approverId;
        Amount = amount;
        DecidedAt = decidedAt;
    }

    /// <summary>The approved expense.</summary>
    public ExpenseId ExpenseId { get; init; }

    /// <summary>The employee who approved the expense.</summary>
    public ApproverId ApproverId { get; init; }

    /// <summary>The approved amount.</summary>
    public Money Amount { get; init; }

    /// <summary>The time the approval was decided.</summary>
    public DateTimeOffset DecidedAt { get; init; }
}
```

**Checked by:** `dotnet build` reports `LS1007` for a domain event that is not an internal sealed immutable class with an explicit constructor and init-only properties, and for a domain event declared as a record or with a primary constructor or a mutable member, and `litespec check` reports `code-placement-drift` for a subfolder, a hand-written file, or a nested type under `Events/`.

### Reject Business Violations with Domain Exceptions

**ID:** `litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** A rejected business rule MUST throw a `DomainException` subclass that exists only as a top-level, non-partial, `sealed class` generated file named `{Root}{Refusal}DomainException` in `Domain/{Aggregate}/Exceptions/{Root}{Refusal}DomainException.generated.cs`, carrying the refusal `code` directly and one mark naming its rule, with no hand-written partial companion, in the flat generated-only `Exceptions/` folder with zero subfolders, zero hand-written files, and zero nested or inline `*DomainException` classes inside aggregates, builders, services, value objects, or transitions.

**Rationale:** One exception type per rule puts the stable code and the message in the type. The call site passes domain values, and two rules share a type by accident no more. A shared rule exception with caller-supplied codes lets any caller invent a code and lets unrelated rules merge silently. Each exception's code equals the refusal `code` on the result record it answers.

The root factory and methods check an invariant rule, and the use-case validator or the root method checks a precondition rule. A hand-written file or a concept subfolder under `Exceptions/` never suppresses the generated type: sync still emits the canonical generated file and the placement check blocks the hand-written file loudly instead of leaving a dead shadow. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:**

```csharp
// One type per rule; the type owns the code and message.
if (allocation.Count == 0)
{
    throw new RefundAllocationRequiredDomainException();
}

if (allocation.Any(line => line.Quantity <= 0))
{
    throw new RefundAllocationQuantityInvalidDomainException();
}
```

```csharp
// Exceptions/RefundAllocationRequiredDomainException.generated.cs (sealed generated exception)
/// <implements>rule/refunds.allocation-required</implements>
internal sealed class RefundAllocationRequiredDomainException : DomainException
{
    public RefundAllocationRequiredDomainException()
        : base("A refund requires at least one allocation line.")
    {
    }
}
```

From the refusal result the rule names, the generator writes `public override string Code => "refunds.allocation-required";`. Malformed caller input stays with Application validators, and command handlers catch no expected Domain exceptions: the host maps them through the documented error boundary.

**Checked by:** `dotnet build` reports `LS1005` for a throw outside a `DomainException` subclass, `LS1006` for a sealed leaf exception that is open or carries no `Code` property, and `LS1024` for a domain exception anywhere in Domain whose name does not end in `DomainException`, and `litespec check` reports `code-placement-drift` for a subfolder or a hand-written file under `Exceptions/`. `LS1006` and `ClosedFolderDomainChecks` enforce the rule that every `DomainException` subclass exists only as a top-level, non-partial, `sealed class` generated file in `Domain/{Aggregate}/Exceptions/{Root}{Refusal}DomainException.generated.cs`, and a nested or inline `*DomainException` class or a hand-written exception file is a hard failure.

### Throw Only Refusal Codes the Module Owns

**ID:** `litespec/packs/dotnet/domain#throw-only-refusal-codes-the-module-owns`

**Strength:** required

**Applies to:** artifact: aggregate, value-object

**Statement:** Each refusal code a module declares MUST be carried by at most one exception type, in the module that declares it, under the aggregate whose set declares the refusal.

**Rationale:** A refusal code tells the caller which module refused and why. An exception in one module that carries another module's code blames the wrong owner, and two exception types carrying one code leave the caller unable to tell which rule failed. One carrying type per code in the declaring module keeps the blame and the rule behind each code fixed. Each aggregate declares the refusals its rules raise once in its own set, with the module set keeping the refusals no aggregate raises. This provision binds [Backend Domain](../../core/backend-domain.md) for .NET.

**Example:** The spending module declares `spending.receipt-missing`, and only its `ExpenseReceiptMissingDomainException` carries that code:

```csharp
// Exceptions/ExpenseReceiptMissingDomainException.generated.cs (sealed generated exception)
/// <implements>rule/expense.receipt-required-above-threshold</implements>
internal sealed class ExpenseReceiptMissingDomainException : DomainException
{
    public ExpenseReceiptMissingDomainException()
        : base("An expense above the receipt threshold carries no receipt.")
    {
    }
}
```

From the refusal result the rule names, the generator writes `public override string Code => "spending.receipt-missing";`. A receipt exception in the reporting module carrying `spending.receipt-missing`, or a second spending exception carrying the same code, breaks this rule.

**Checked by:** `litespec check` reports `refusal-module-foreign` (level S) for a refusal code carried from another module's code, `refusal-code-duplicate` (level S) for a refusal code two exception types carry, and `code-placement-drift` or `record-placement-invalid` for a refusal and its exception declared under different homes.

### Declare Shared Domain Contracts Once in the Kernel

**ID:** `litespec/packs/dotnet/domain#declare-shared-domain-contracts-once-in-the-kernel`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The shared Domain contracts `AggregateRoot`, `Entity`, `IAggregateRoot`, `IDomainEvent`, `DomainException`, `ITypedId`, and `Money` MUST be declared once in the Kernel assembly or under a `Kernel` folder so every module references that single declaration, and no second declaration of any of them sits in a module.

**Rationale:** Every module raises events, throws domain exceptions, and identifies aggregates through these contracts. A second declaration in a module makes two contracts with one name that drift apart, so a handler in one module stops recognizing the events and exceptions of another. One Kernel declaration keeps generic handling, outbox harvesting, and refusal mapping working across modules with the same mechanics. `DomainException` takes the message in its constructor and declares `Code` abstract, so each sealed generated refusal exception carries its code as an override in its generated file. Generic handling constrains its parameters with `IAggregateRoot`.

**Example:** Claimwick declares `AggregateRoot<TId>`, `IDomainEvent`, and `DomainException` once in its Kernel, and the spending module's `Expense` root derives from that `AggregateRoot<ExpenseId>`. A spending copy of `AggregateRoot<TId>` outside the Kernel breaks this rule, because the module then carries its own base type beside the Kernel one:

```csharp
public interface IDomainEvent;

public abstract class DomainException : Exception
{
    protected DomainException(string message)
        : base(message)
    {
    }

    public abstract string Code { get; }
}

public interface ITypedId
{
    Guid Value { get; }
}

public abstract class AggregateRoot<TId> : Entity<TId>, IAggregateRoot
    where TId : struct, ITypedId
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected AggregateRoot(TId id)
        : base(id)
    {
    }

    public IReadOnlyCollection<IDomainEvent> StagedDomainEvents =>
        _domainEvents.AsReadOnly();

    protected void RaiseDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }

    public IReadOnlyList<IDomainEvent> DrainDomainEvents()
    {
        var drained = _domainEvents.ToList();
        _domainEvents.Clear();
        return drained;
    }
}
```

In the example, `DrainDomainEvents` is event-delivery mechanics: the outbox harvester calls it to stage the pending events into the same commit as the aggregate change, and the persistence serializer excludes `StagedDomainEvents` by name so a stored document never carries pending events. Concrete aggregates validate that `id.Value` is not `Guid.Empty` before or while calling the base constructor.

**Checked by:** `dotnet build` reports `LS1026` for a shared Kernel contract declared outside the Kernel assembly and outside a `Kernel` folder.

### Name Aggregate Parts After Their Root

**ID:** `litespec/packs/dotnet/domain#name-aggregate-parts-after-their-root`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** Every type declared under `Domain/{Plural}/` MUST start its name with the aggregate root name, or with `I{Root}` for the aggregate repository interface, so each part names its owner.

**Rationale:** A Domain type name travels without its folder: a handler, a test, and an error message each name `LineAmount` with nothing that says which aggregate owns it. Prefixing every aggregate-owned entity, value, state, event, and exception with its root keeps every Domain name unambiguous across modules and parallel editing sessions, and lets a reader find the owner from the name alone. Strict canonical naming applies in LiteSpec v7 with no short-name or `clrType` override flexibility, naming and folder rules stay strict and rigid in v7, and flexibility overrides are deferred to later versions once strict baselines prove out.

**Example:** In Claimwick, `ExpenseLineAmount` under `Domain/Expenses/` passes because it carries the `Expense` prefix, while `LineAmount` in the same folder reports `LS1022`. The library keeps the same shape: `LoanFine` under `Domain/Loans/` names its root, and a bare `Fine` there would report.

**Checked by:** `dotnet build` reports `LS1022` for a type under `Domain/{Plural}/` whose name lacks its aggregate root prefix.

### Split a Large Root into One File per Action

**ID:** `litespec/packs/dotnet/domain#split-a-large-root-into-one-file-per-action`

**Strength:** required

**Applies to:** artifact: aggregate

**Statement:** An aggregate root MUST hold at most 500 executable lines and at most 25 public members summed across all of its partial files, declaring each business action in its own file `{Root}.{UseCase}.cs` under `UseCases/{UseCase}/` and implementing the generated `partial void {Act}Body(...)` hook for that action once a root passes either budget.

**Rationale:** A root grows with every business action it owns, and one file holding every action reads as one long listing. Splitting the root into one folder per use case keeps each action readable on its own while the root stays the single entry point to its aggregate. The budget counts every partial file together, so spreading actions across files cannot hide a root that outgrew its cohesion. Each folder name is the declared use case in PascalCase, so `Domain/Expenses/UseCases/ApproveExpense/` mirrors `Application/UseCases/Expenses/ApproveExpense/` and `WebApi/Expenses/ApproveExpense/`, and the action rules stay private to the root.

**Example:** In the Claimwick product, the expense root keeps its identity and state in `Expense.cs`, its submission factory and allocation rules in `UseCases/SubmitExpense/Expense.SubmitExpense.cs`, and its approval in `UseCases/ApproveExpense/Expense.ApproveExpense.cs`:

```csharp
// UseCases/SubmitExpense/Expense.SubmitExpense.cs
internal sealed partial class Expense
{
    internal partial void SubmitBody(
        EmployeeId employeeId,
        IReadOnlyList<ExpenseLineInput> lines,
        DateTimeOffset submittedAt)
    {
        // Builds the lines and the cost-center allocation and records the submitted event.
        // The generated guard in Expense.generated.cs selects the submitted state.
    }
}
```

**Checked by:** `dotnet build` reports `LS1028` for an aggregate root exceeding 500 executable lines or 25 public members summed across all of its partial declarations.

## Conventions

None.
