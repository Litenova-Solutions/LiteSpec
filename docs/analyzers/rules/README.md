# Overview

When a build error names a rule ID, open the page with the same ID below. Each rule page names the provision the rule enforces, shows where the diagnostic sits, lists what the rule ignores, and explains the fix, with a failing example beside a passing one. The 134 rules are grouped by the layers they run in, with a one-line summary of what each rule reports.

## Domain Rules

Rules `LS1001` to `LS1028` check Domain modeling. `LS1014` runs in every production layer, `LS1020` runs in Domain and Application, `LS1023` and `LS1026` run in every production layer, and the rest run in Domain only.

- [LS1001: Domain References an Outer-Layer Concern](ls1001.md): reports a Domain use of an outer-layer namespace.
- [LS1002: Domain Declares an Enum](ls1002.md): reports any enum declared in Domain.
- [LS1003: Aggregate Has No State Record](ls1003.md): reports an aggregate carrying no `State` record.
- [LS1004: State Case Is Not Sealed](ls1004.md): reports a state case left open for extension.
- [LS1005: Domain Throws a Non-Domain Exception](ls1005.md): reports a throw of any other exception type.
- [LS1006: Domain Exception Is Open, Lacks Code, Is Nested, or Is Outside the Flat Exceptions Folder](ls1006.md): reports a `DomainException` subclass that is open, carries no `Code`, is nested, or sits outside a flat `Domain/{Aggregate}/Exceptions/` folder. LS1024 owns the suffix, while LS1006 owns sealing, the `Code` property, top-level declaration, and flat `Domain/{Aggregate}/Exceptions/` placement.
- [LS1007: Domain Event Is Not an Immutable Sealed Class](ls1007.md): reports a domain event that is not a sealed immutable class with an explicit constructor implementing `IDomainEvent`.
- [LS1008: Domain Uses Binary Floating Point](ls1008.md): reports a `double` or `float` type in Domain.
- [LS1009: Domain Reads a Nondeterministic Value](ls1009.md): reports Domain reading the clock, randomness, or a new identifier.
- [LS1010: Repository Exposes a Query Surface](ls1010.md): reports a repository interface exposing a query surface.
- [LS1011: Public Domain Contract Is Undocumented](ls1011.md): reports a public Domain type or member with no XML documentation.
- [LS1012: Identifier Is Not a Strongly Typed Value](ls1012.md): reports a raw or malformed identifier in Domain.
- [LS1013: Switch Leaves a Sealed Case to Its Discard Arm](ls1013.md): reports a switch leaving a sealed case to its discard arm.
- [LS1014: Aggregate Part Constructed Outside Its Domain Folder](ls1014.md): reports construction of an aggregate part outside its `Domain/` folder.
- [LS1015: Aggregate Type Exposes Mutable State](ls1015.md): reports a public constructor, a public setter, or a public mutable collection, arrays included, on an aggregate type other than the root, and a public constructor, a public, internal, or protected internal setter, or a public, internal, or protected internal mutable collection, arrays included, on the aggregate root.
- [LS1016: Aggregate References Another Aggregate by Object](ls1016.md): reports an aggregate property typed as another aggregate's root or entity.
- [LS1017: Validated Value Type Offers No Non-Throwing Parse](ls1017.md): reports a throwing constructor with no `TryParse` beside it.
- [LS1018: Static Helper Class in Domain](ls1018.md): reports a procedural static class in Domain that is not an extension-method class.
- [LS1019: Asynchronous Method in Domain](ls1019.md): reports a Domain method returning a task, outside a repository interface.
- [LS1020: Stateless Class Instantiated to Call a Procedure](ls1020.md): reports a `new` expression creating a stateless class only to call a procedure on it.
- [LS1021: Static Pass-Through Method on an Aggregate Root](ls1021.md): reports a public static method on an aggregate root that returns or throws a Domain exception or uses a Domain service.
- [LS1022: Domain Aggregate Type Lacks Its Root Prefix](ls1022.md): reports a type under `Domain/{Plural}/` whose name does not start with its aggregate root name.
- [LS1023: Domain Service Name or Placement Is Wrong](ls1023.md): reports a Domain service class missing its `DomainService` suffix or placed outside `Domain/Services/`.
- [LS1024: Domain Exception Lacks DomainException Suffix](ls1024.md): reports an exception under `Domain/{Plural}/Exceptions/` that does not end in `DomainException`.
- [LS1025: Closed Set Record Lacks Code or Code Factory](ls1025.md): reports an abstract closed-set record with no string `Code` property or no `FromCode` or `TryFromCode` factory.
- [LS1026: Shared Kernel Contract Redeclared Outside Kernel](ls1026.md): reports a shared Kernel contract named `AggregateRoot`, `Entity`, `IDomainEvent`, `DomainException`, or `Money` declared outside the Kernel assembly and outside a `Kernel` folder.
- [LS1027: Aggregate Declares a Dummy Overload](ls1027.md): reports a public aggregate root method that only forwards by casting or wrapping an argument or takes an Application type.
- [LS1028: Aggregate Root Exceeds Cohesion Budget](ls1028.md): reports an aggregate root exceeding 500 executable lines or 25 public members across all partial declarations.

## Outer-Layer Rules

Rules `LS2001`, `LS2003` to `LS2007`, and `LS2009` to `LS2078` run across layers, as each page states.

- [LS2001: Implementation Type Is Not Internal Sealed](ls2001.md): reports an implementation type visible outside its assembly or open to extension.
- [LS2003: WebApi Uses an MVC Controller](ls2003.md): reports a class derived from `ControllerBase` or carrying `ApiController`.
- [LS2004: Command Handler Writes Through a Document Session](ls2004.md): reports a command handler holding a document session or database context.
- [LS2005: Handler Name Lacks Its Command or Query Suffix](ls2005.md): reports a handler name missing its `CommandHandler` or `QueryHandler` suffix.
- [LS2006: Endpoint Name Lacks Its Suffix](ls2006.md): reports an endpoint name missing its `Endpoint` suffix.
- [LS2007: Reaction or Job Name Hides Its Kind](ls2007.md): reports a reaction or job name that hides its kind.
- [LS2009: Message Part Not Named After Its Owner](ls2009.md): reports a message, event, read-model, or transport part whose name does not start with its owner.
- [LS2010: Repository Variable Not Named After Its Interface](ls2010.md): reports a repository variable whose name does not follow its interface.
- [LS2011: Query Handler Takes a Repository](ls2011.md): reports a query handler taking a repository in its constructor.
- [LS2012: Handler Authorizes Itself](ls2012.md): reports a handler that authorizes itself or takes the authorization guard.
- [LS2013: Audit Value Read from the Message in the Handler](ls2013.md): reports a handler audit value the message already carries.
- [LS2014: Command Handler Finds or Creates](ls2014.md): reports a handler that creates only where its find came back empty.
- [LS2015: Command Handler Changes Records in a Loop](ls2015.md): reports a handler writing through a repository inside a loop.
- [LS2016: Handler Takes a Pipeline-Owned Collaborator](ls2016.md): reports a handler taking the unit of work, the outbox, or another listed collaborator.
- [LS2018: File Names a Type Outside Its Layer](ls2018.md): reports an Application, Ports, ReadModels, WebApi, or Mcp file naming a type its layer may not use, a Rulebooks type from WebApi or Mcp, or a database context or Entity Framework Core type from Ports.
- [LS2019: Use Case Names a Type of Another Use Case](ls2019.md): reports a use case folder naming a type from another use case folder.
- [LS2020: Module Names a Type Outside Another Module's Contracts](ls2020.md): reports a module naming another module past its `Contracts/` folder.
- [LS2021: Message Sent Outside an Entry Point](ls2021.md): reports a command mediator held outside a reaction or a job, a query mediator held outside a handler, reaction, or job, and an event mediator held outside the platform.
- [LS2022: Event Published by User Code](ls2022.md): reports user code naming the event mediator or an event publisher.
- [LS2023: Class Implements Two Message Definitions](ls2023.md): reports a class implementing two message definition contracts.
- [LS2024: Module Holds Platform-Owned Capability Code](ls2024.md): reports serializer, store, guard, or converter code in a module.
- [LS2025: Adapter Names a Type Outside Its Layer](ls2025.md): reports an `Infrastructure/{Port}/` adapter naming a Domain type outside its ports' signatures or a WebApi type.
- [LS2026: Model Duplicated in Two Use Case Folders](ls2026.md): reports a record declared with the same members in two use case folders.
- [LS2027: Application Does Infrastructure Work](ls2027.md): reports archive, serialization, or document work in Application.
- [LS2028: Module Exposes a Public Type Outside Contracts](ls2028.md): reports a public type in a module project outside its entry type.
- [LS2029: File Names a Contract Type Outside Its Layer](ls2029.md): reports another module's public query or result named outside a handler, reaction, or job, a public command named outside a reaction or a job, and a module identifier named in the Platform.
- [LS2030: Contracts Project Declares an Interface](ls2030.md): reports an interface in a Contracts project, which publishes data only.
- [LS2031: Event Name Lacks Its Kind Suffix](ls2031.md): reports an event type whose name does not end in its kind suffix.
- [LS2032: Queryable Contains over Typed Identifiers](ls2032.md): reports a `Contains` over typed identifiers inside a queryable expression.
- [LS2033: LoadMany on a Typed-Identifier Document](ls2033.md): reports a multi-load of documents identified by a typed identifier.
- [LS2034: Mediator Call Without Explicit Mediation Settings](ls2034.md): reports a mediator call in an event handler that lists no identity.
- [LS2035: Unknown Record Thrown as a Generic Exception](ls2035.md): reports a generic throw for a null check after a repository or session load.
- [LS2036: Production Code Reads the Clock Directly](ls2036.md): reports a static clock read outside Domain.
- [LS2037: Identity Value Read in a Queryable Expression](ls2037.md): reports a read of the document identity value inside a queryable expression.
- [LS2038: Module References a Variant Set](ls2038.md): reports a module naming a type of a variant set project.
- [LS2039: Variant Set Declares Logic](ls2039.md): reports a branch, loop, switch, call, or throw in a variant set.
- [LS2040: Rulebook Key Built from a String Literal](ls2040.md): reports a rulebook key built from a string literal outside a variant set.
- [LS2041: Closed-Set Code or Refusal Compared or Written as a String Literal](ls2041.md): reports a closed-set `Code` compared to a string literal or a refusal exception returning a raw string literal instead of a synced constant.
- [LS2042: Result Not Named After Its Use Case and Message Kind](ls2042.md): reports a command or query result not named {UseCase}CommandResult or {UseCase}QueryResult.
- [LS2043: Handler Exceeds Constructor Dependency Budget](ls2043.md): reports a command or query handler injecting more than its budget allows: six, plus one per aggregate a command writes beyond four.
- [LS2044: Ambient Execution Context Read Directly](ls2044.md): reports a read of `AmbientExecutionContext.Current`.
- [LS2045: Procedural Static Class in Application](ls2045.md): reports a static helper class in Application that is not an extension-method class.
- [LS2046: Asynchronous Read Inside a Loop](ls2046.md): reports a loop performing an asynchronous read on each pass.
- [LS2047: Batch Sweep, Polling Loop, or Broad Catch in Command Handler](ls2047.md): reports a command handler sweeping a table, polling with a delay, or catching `System.Exception`.
- [LS2048: Direct Instantiation of a Domain Service](ls2048.md): reports a command or query handler constructing a Domain service with `new`.
- [LS2049: Application Mapper Performs I/O or Business Decisions](ls2049.md): reports an Application mappings class reaching past translation.
- [LS2050: Inbound Message Parser Performs I/O or Domain Lookups](ls2050.md): reports an inbound message parser holding a store, context, mediator, rulebook, or port dependency.
- [LS2051: Read-Model Type Performs I/O](ls2051.md): reports a read-model type that performs input or output.
- [LS2052: Repository Crosses Its Aggregate Root Boundary](ls2052.md): reports a repository querying another aggregate's root or calling a Domain service.
- [LS2053: Unfiltered Full-Table Load](ls2053.md): reports a bulk list load with no `Where` predicate.
- [LS2054: Event Handler Writes a Read Model by Hand](ls2054.md): reports an event handler in Application that adds, updates, removes, or saves a read-model set by hand.
- [LS2055: Platform Names a Module](ls2055.md): reports a Platform file naming a module type or hard-coding a module name.
- [LS2056: MCP Tool Adapter in WebApi](ls2056.md): reports an MCP tool adapter or `*Mcp*` transport type under WebApi.
- [LS2057: Endpoint Binds a Raw Guid Identifier](ls2057.md): reports an endpoint handler method binding a route or query identifier as a raw `Guid`.
- [LS2058: Endpoint Reads the Session by Hand](ls2058.md): reports an endpoint reading the session or claims by hand.
- [LS2059: Endpoint Returns an Untyped Result](ls2059.md): reports an endpoint handler returning an untyped result.
- [LS2060: WebApi Binding Mixes Route and Query Sources](ls2060.md): reports a `*Route` binding with `[FromQuery]` or a `*QueryString` binding with `[FromRoute]`, or a GET query string named `*Request` or `*Filter`.
- [LS2061: Architectural Suffix Placed in the Wrong Folder](ls2061.md): reports a type whose architectural suffix sits in the wrong folder, a driven port interface whose role is off the closed table (`Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, `Provider`), or a name ending in `Port`.
- [LS2062: Handler or Repository Commits Directly](ls2062.md): reports a handler or repository calling `SaveChanges` or `SaveChangesAsync` on a document session, a database context, or a unit of work.
- [LS2063: Tenant-Scoped Query Omits Tenant Filter](ls2063.md): reports a tenant-scoped query handler calling a Marten `Query` call with no tenant filter.
- [LS2064: Input Validator Holds Outer Dependency or Declares No Rule](ls2064.md): reports a validator holding a repository, session, mediator, rulebook, or port, a validator declaring no rules, and a paged or filtered query with no validator.
- [LS2065: Command Handler Calls Multiple Acts or Branches on Root State](ls2065.md): reports a command handler calling more than one act on one loaded root, or branching on the root's own state member.
- [LS2066: Stored Aggregate Configuration Omits Optimistic Concurrency](ls2066.md): reports a stored aggregate configuration with no Marten `UseOptimisticConcurrency(true)` and no EF Core concurrency token or row version.
- [LS2067: Commit Called Outside the Single Platform Post Handler](ls2067.md): reports a `SaveChanges` call on a session, context, or unit of work outside the single Platform commit post-handler.
- [LS2068: Raw HttpClient Construction or Registration Without Resilience](ls2068.md): reports raw `HttpClient` construction in production code, and an `AddHttpClient` registration in a port adapter folder or Platform without an explicit timeout and a resilience handler.
- [LS2069: Seed Type Compiles Without DEBUG](ls2069.md): reports a type carrying a `seeds` mark in a build that does not define `DEBUG`.
- [LS2070: Marten Load or Delete Uses Wrong Identifier Type](ls2070.md): reports a Marten load, delete, or existence check passing the wrong identifier type.
- [LS2071: Tenantless System Identity Dispatched to Tenant-Required Message](ls2071.md): reports a nested mediation call passing `ExecutionIdentity.System` without `TenantId` to a tenant-required message.
- [LS2072: Raw Cross-Module Command Construction](ls2072.md): reports constructing another module's command directly with `new` outside the owning module and generated dispatch factories.
- [LS2073: Handler Injects a Dependency Bag](ls2073.md): reports a handler or job injecting an Application dependency or a bag bundling multiple repositories, sessions, or ports.
- [LS2074: Handler Exceeds Its Size Budget](ls2074.md): reports a command or query handler exceeding its statement, complexity, executable line, or private-helper budget.
- [LS2075: Handler Builds a Large Inline Mapping](ls2075.md): reports a handler constructing a ten-or-more-member or three-level-nested object inline instead of in `{UseCase}Mappings`.
- [LS2076: Imperative Leak in Application](ls2076.md): reports service-provider resolution, literal GUID parsing, direct `TimeZoneInfo` or `RandomNumberGenerator` reads, `permission/` literals outside `*Permissions`, or `InvalidOperationException` throws in Application.
- [LS2077: Command Handler Uses a Read Context or List Query Pages in Memory](ls2077.md): reports a command handler taking `IReadDbContext` or `IQuerySession`, or a list query paging in memory after `LoadListAsync` or `ToListAsync`.
- [LS2078: Outer-Layer Type Exceeds Size Budget](ls2078.md): reports a non-generated repository, read-model reader, port adapter, or endpoint exceeding 250 executable lines or 12 methods.

## Naming and Style Rules

Rules `LS3001` to `LS3011` run in every production layer (`LS3009` runs in Application; `LS3010` runs outside the declared Kernel).

- [LS3001: Asynchronous Method Name Lacks Async](ls3001.md): reports an async method whose name does not end in `Async`.
- [LS3002: CancellationToken Is Not the Last Parameter](ls3002.md): reports a cancellation token that is misplaced or misnamed.
- [LS3003: File Does Not Match Its Primary Type](ls3003.md): reports a C# file whose name differs from its primary type.
- [LS3004: Concrete Class Is Not Sealed](ls3004.md): reports an unsealed class nothing derives from.
- [LS3005: Class or Struct Declares a Primary Constructor](ls3005.md): reports a class or struct primary constructor.
- [LS3006: Member or Record Exceeds Parameter Budget](ls3006.md): reports a method or record past its parameter budget.
- [LS3007: Member Exceeds Nullable Parameter Budget](ls3007.md): reports a member past its nullable parameter budget.
- [LS3008: Member Declares Boolean Trap Parameters](ls3008.md): reports a member declaring more than one boolean parameter.
- [LS3009: Message Part Data Type Declares Behavior or Injected Services](ls3009.md): reports a type under Application `Inputs/` or `Outputs/` that declares non-trivial methods or injects services.
- [LS3010: Production Type or Folder Uses a Banned Vague Name](ls3010.md): reports a production type or folder outside the Kernel using a banned vague name such as `Helper`, `Manager`, `Util`, `Common`, `Shared`, `Coordinator`, or `*Factory`.
- [LS3011: Comment-Only Code File Declares No Types](ls3011.md): reports a non-generated C# source file in a claimed layer that declares zero types outside `AssemblyInfo.cs`, `GlobalUsings.cs`, and assembly-attribute or global-using files.

## Test Rules

Rules `LS4001` to `LS4010` run in test projects only, and only in a project that claims the proof layer.

- [LS4001: Test Contains No Assertion](ls4001.md): reports a test that asserts nothing.
- [LS4002: Scenario Phase Violates Its Role](ls4002.md): reports an assertion in `Given` or `When`, a dispatch in `Then`, or setup in `When`.
- [LS4003: Scenario When Phase Executes More Than One Proved Act](ls4003.md): reports a `When` phase that executes more than one proved act.
- [LS4004: Test Constructs or Resolves a Handler or Repository Directly](ls4004.md): reports a test that constructs or resolves a handler or repository directly, or substitutes for a handler, repository, `DbContext`, or `DocumentSession` type.
- [LS4005: Scenario Test Accesses Persistence Context Directly](ls4005.md): reports a scenario test that accesses a persistence context directly.
- [LS4006: Test Uses Polling or Sleep Wait Instead of Deterministic Drain](ls4006.md): reports a test that sleeps or polls instead of draining deterministically.
- [LS4007: Test Contains a Tautological or Negated Refusal Assertion](ls4007.md): reports a tautological assertion or a negated refusal assertion.
- [LS4008: Test Method Declared Inside a Support Folder](ls4008.md): reports a test method declared inside a `Support/` folder.
- [LS4009: Test or Support Type Violates Naming Conventions](ls4009.md): reports a test or support type that breaks the naming conventions for its role.
- [LS4010: Test Method Missing Arrange, Act, or Assert Comment](ls4010.md): reports a test method missing an `Arrange`, `Act`, or `Assert` comment, or placing them out of order.

## Traceability Rules

Rules `LS5003` to `LS5005`, `LS5009`, `LS5011`, `LS5012`, and `LS5014` to `LS5018` run across layers, as each page states.

- [LS5003: Code Element Carries the Wrong Number of Marks](ls5003.md): reports an element whose mark count differs from what its kind takes.
- [LS5004: Mark Uses the Undeclared Style](ls5004.md): reports a mark in the style the project did not declare.
- [LS5005: Runtime Value Differs from Its Record](ls5005.md): reports a hand-written event `Classification` or exception `Code` differing from its record.
- [LS5009: Two Permissions Generate One Constant Name](ls5009.md): reports two permissions generating one constant name.
- [LS5011: One Message Maps to Two Use Cases](ls5011.md): reports one message mapped to two use cases.
- [LS5012: Permission Grants an Undeclared Role](ls5012.md): reports a permission granting a role no record declares.
- [LS5014: Development Shortcut Compiled Without DEBUG](ls5014.md): reports a development shortcut compiled into a build without `DEBUG`, or tagged with no reason.
- [LS5015: Code File Inside Claimed Root Resolves to No Layer](ls5015.md): reports a non-generated C# file inside a claimed source or test root that resolves to no architecture layer.
- [LS5016: Mark Uses Invalid or Missing Facet](ls5016.md): reports a supporting artifact mark with a missing or invalid facet, or a primary mark with a facet.
- [LS5017: Application Type Has No Recognized Role](ls5017.md): reports a top-level class or struct in a claimed Application folder outside exempt folders without a recognized role suffix.
- [LS5018: Code Disagrees With Synced Model Bridge](ls5018.md): reports spec-to-code parity mismatches against the synced `litespec-model.json` Roslyn `AdditionalFile`.
- [LS2080: Domain Clock Reference](ls2080.md): Domain code references a clock port or reads system time directly.
- [LS2081: Closed Set Not Closed by Nesting](ls2081.md): Closed-set base lacks nested cases or has a top-level derived type.
- [LS2082: Closed Set Lacks Persistence Constructor](ls2082.md): Closed-set base lacks a private parameterless constructor for store round-tripping.
- [LS2083: Domain History or Audit Entry](ls2083.md): Domain type models an append-only history or audit entry inside the write model.
- [LS2084: Domain Revision or Version Leak](ls2084.md): Domain type leaks persistence revision/version parameters, base properties, or conflict exceptions.
- [LS2085: Anchored Domain Naming Violation](ls2085.md): Public Domain type repeats a concept word or ends in a redundant reference suffix.
- [LS2086: Handler Injects Pipeline Collaborator](ls2086.md): Command or query handler injects IAccessAuthorizer or IAuditTrail directly.
- [LS2087: Duplicate Audit Definition](ls2087.md): More than one IAuditDefinition implementation targets the same message type.
- [LS2088: Repository Query Lacks Scope Parameter](ls2088.md): Repository collection query method omits an explicit tenant or parent scope parameter.
- [LS2089: Integration Event Contract Leak](ls2089.md): Contracts integration event exposes a Domain type or personal data field name.
- [LS2090: Raw Storage Access Outside Sanctioned Persistence Slot](ls2090.md): Bans `mt_doc_` literals and raw SQL outside sanctioned Persistence slots.
- [LS2091: Duplicate Cross-Module Reader or Ports Model Type](ls2091.md): Refuses consumer-side `I*Reader` ports duplicating owner-side contract readers.
- [LS2092: Unreasoned or Generatable Custom Handler](ls2092.md): Requires closed `customHandlerReason` on hand-written handlers and refuses generatable templates.
- [LS2093: Hand-Written Hosted Background Loop in Module Project](ls2093.md): Refuses hand-written `BackgroundService` or `IHostedService` loops in module projects.
- [LS2094: Undeclared or Duplicate HttpClient Usage](ls2094.md): Refuses undeclared `HttpClient` usage and duplicate named `AddHttpClient` registrations.
- [LS2095: Serialization or Persistence Attribute in Domain](ls2095.md): Refuses `Json*`, `Bson*`, and persistence attributes inside Domain code.
- [LS2096: EF Core Read Query Omits AsNoTracking](ls2096.md): Requires `.AsNoTracking()` on EF Core read queries in query handlers and readers.
- [LS2097: False-Pattern Discipline Violation](ls2097.md): Bans `*Mappings` and non-saga `*Orchestrator` types, no-op `Add*` extensions, banned extension targets, and non-interface `*Guard` types.
- [LS4011: Unjustified Raw Acceptance Request](ls4011.md): Acceptance test outside Support/ calls world.SendAsync/ArrangeAsync/SendBytesAsync without a justifying comment above it.
- [LS5019: LiteSpec Analyzer Severity Lowered Below Error](ls5019.md): Reports effective `dotnet_diagnostic.LS*.severity` lowerings lacking a live exact-path waiver.
- [LS5020: Synced Model Bridge Missing or Stale](ls5020.md): Reports a missing, outdated, or stale `.litespec/generated/litespec-model.json` at compilation end.
