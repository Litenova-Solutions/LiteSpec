# LiteSpec.Analyzers

## Audience

Developers who add the LiteSpec analyzers to a .NET application, and who read why a diagnostic appears on a line.

## What It Is

These Roslyn analyzers check a .NET application against the [LiteSpec](https://litespec.dev) standard. Each error names the provision it enforces and links to it.

## Quick Start

Add the package to each application project, or once in `Directory.Build.props`:

```xml
<ItemGroup>
  <PackageReference Include="LiteSpec.Analyzers" Version="7.0.0" PrivateAssets="all" />
</ItemGroup>
```

The package requires the .NET 9.0.300 SDK, Visual Studio 17.14, or later.

## Layout

### How a File Gets Its Layer

Each rule runs only on the files in the layers its provision covers. A file takes its layer from the nearest layer folder (`Domain/`, `Application/`, `Infrastructure/`, `WebApi/`, `Mcp/`, `Ports/`, `ReadModels/`, with `Contracts/` counting as `Application`): a file's layer is its top folder in the module, and its use case is the next folder. A file in a sibling `{Product}.{Module}.Contracts` project counts as `Application` and maps to its owner module. A file with no layer folder on its path falls back to its role suffix: `Endpoint`, `Request`, and `Response` mean `WebApi`, while `Command`, `Query`, `Result`, `Handler`, `Validator`, `Job`, and `Worker` mean `Application`. A module project names no layer, so each of its files takes its layer from its folder. A Kernel project counts as `Domain` and a Platform project as `Infrastructure`; a host project counts as `WebApi` or `Worker` by its assembly name (`Claimwick.Api` reads as `WebApi` beside `Claimwick.WebApi`), and a test project counts as `Test`. A rulebook model project under `src/Rulebooks/` counts as `Domain`, and a variant set project counts as no layer, so only the set rule checks it.

A file the rules cannot place stays quiet.

### Rules

| ID | Layer | What it reports | Provision |
|:---|:---|:---|:---|
| LS1001 | Domain | A persistence, web, messaging, mediator, logging, configuration, injection, or serialization type, or an Application, Ports, Infrastructure, or WebApi type | [Keep Domain free of outer-layer concerns](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-domain-free-of-outer-layer-concerns) |
| LS1002 | Domain | An enum | [Model every closed set of domain values without enums](https://litespec.dev/7.0.0/packs/dotnet/domain/#model-every-closed-set-of-domain-values-without-enums) |
| LS1003 | Domain | An aggregate with no `State` property typed as an abstract record | [Model every aggregate lifecycle with state records](https://litespec.dev/7.0.0/packs/dotnet/domain/#model-every-aggregate-lifecycle-with-state-records) |
| LS1004 | Domain | A state case record that is not sealed | [Model every aggregate lifecycle with state records](https://litespec.dev/7.0.0/packs/dotnet/domain/#model-every-aggregate-lifecycle-with-state-records) |
| LS1005 | Domain | A thrown exception that is not a `DomainException` or an argument guard | [Reject business violations with Domain exceptions](https://litespec.dev/7.0.0/packs/dotnet/domain/#reject-business-violations-with-domain-exceptions) |
| LS1006 | Domain | A `DomainException` subclass that is not sealed, carries no `Code` property, is nested, or sits outside a flat `Domain/{Aggregate}/Exceptions/` folder | [Reject business violations with Domain exceptions](https://litespec.dev/7.0.0/packs/dotnet/domain/#reject-business-violations-with-domain-exceptions) |
| LS1007 | Domain | A domain event that is not a sealed immutable class with an explicit constructor implementing `IDomainEvent` | [Raise immutable domain facts](https://litespec.dev/7.0.0/packs/dotnet/domain/#raise-immutable-domain-facts) |
| LS1008 | Domain | A `double` or `float` | [Keep binary floating point out of exact quantities](https://litespec.dev/7.0.0/core/backend-domain/#keep-binary-floating-point-out-of-exact-quantities) |
| LS1009 | Domain | A read of the clock, randomness, or a new identifier | [Pass nondeterministic values into Domain](https://litespec.dev/7.0.0/core/backend-domain/#pass-nondeterministic-values-into-domain) |
| LS1010 | Domain | A repository that exposes `IQueryable`, a session, or a generic surface | [Keep repository interfaces in Domain](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-repository-interfaces-in-domain) |
| LS1011 | Domain | A public type or member without XML documentation | [Document every public Domain contract](https://litespec.dev/7.0.0/core/backend-domain/#document-every-public-domain-contract) |
| LS1012 | Domain | An identifier that is not a `readonly record struct` wrapping one `Guid` | [Use strongly typed version 7 identifiers](https://litespec.dev/7.0.0/packs/dotnet/domain/#use-strongly-typed-version-7-identifiers) |
| LS1013 | Domain | A switch that leaves a sealed case of a state or closed-set record hierarchy to its discard arm | [Model every aggregate lifecycle with state records](https://litespec.dev/7.0.0/packs/dotnet/domain/#model-every-aggregate-lifecycle-with-state-records) |
| LS1014 | Every layer | A file outside an aggregate's `Domain/` folder constructing a type from that folder, other than a declared `DomainException` refusal an Application handler, validator, or context loader throws | [Construct aggregate parts only inside the root](https://litespec.dev/7.0.0/packs/dotnet/domain/#construct-aggregate-parts-only-inside-the-root) |
| LS1015 | Domain | A non-root aggregate type with a public setter, constructor, or mutable collection | [Model child entities as sealed classes](https://litespec.dev/7.0.0/packs/dotnet/domain/#model-child-entities-as-sealed-classes) |
| LS1016 | Domain | An aggregate property typed as another aggregate's root or entity | [Reference other aggregates by typed identifier](https://litespec.dev/7.0.0/packs/dotnet/domain/#reference-other-aggregates-by-typed-identifier) |
| LS1018 | Domain | A procedural static class in Domain that is not an extension-method class | [Keep static helper classes out of Domain](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-static-helper-classes-out-of-domain) |
| LS1019 | Domain | A Domain method that returns a task or is async, outside a repository interface | [Keep asynchronous reads out of Domain](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-asynchronous-reads-out-of-domain) |
| LS1022 | Domain | A type declared under `Domain/<Plural>/` whose name does not start with its aggregate root name, or `I<AggregateRoot>` for its repository interface | [Name result parts after their result](https://litespec.dev/7.0.0/workspace/naming/#name-result-parts-after-their-result) |
| LS1023 | Every production layer | A Domain service class with a stacked `ServiceDomainService` suffix, a static or unsealed shape, mutable state, a repository or port dependency, over 3 dependencies, over 3 public methods, or over 150 executable lines, or a `*DomainService` type outside `Domain/Services/` | [Use architectural suffixes](https://litespec.dev/7.0.0/workspace/naming/#use-architectural-suffixes) |
| LS1024 | Domain | A type in `Domain/<Plural>/Exceptions/` that does not inherit `DomainException` or does not end in `DomainException` | [Reject business violations with Domain exceptions](https://litespec.dev/7.0.0/packs/dotnet/domain/#reject-business-violations-with-domain-exceptions) |
| LS1025 | Domain | A closed-set record that lacks a `Code` property or a `FromCode`/`TryFromCode` factory | [Model every closed set of domain values without enums](https://litespec.dev/7.0.0/packs/dotnet/domain/#model-every-closed-set-of-domain-values-without-enums) |
| LS1026 | Domain | A shared Kernel contract redeclared outside the Kernel assembly | [Declare shared Domain contracts once in the Kernel](https://litespec.dev/7.0.0/packs/dotnet/domain/#declare-shared-domain-contracts-once-in-the-kernel) |
| LS1028 | Domain | An aggregate root exceeding 500 executable lines or 25 public members across all partial declarations | [Split a large root into one file per action](https://litespec.dev/7.0.0/packs/dotnet/domain/#split-a-large-root-into-one-file-per-action) |
| LS2001 | Application, Infrastructure, WebApi, Worker | A handler, validator, endpoint, or persistence implementation that is not `internal sealed` | [Keep implementation types internal](https://litespec.dev/7.0.0/packs/dotnet/architecture/#keep-implementation-types-internal) |
| LS2003 | WebApi | An MVC controller | [Exclude MVC controllers from the stack](https://litespec.dev/7.0.0/packs/dotnet/api/#exclude-mvc-controllers-from-the-stack) |
| LS2004 | Application, Infrastructure, Worker | A command handler that writes through a document session or `DbContext` | [Stage aggregate writes through repositories](https://litespec.dev/7.0.0/packs/dotnet/persistence/#stage-aggregate-writes-through-repositories) |
| LS2005 | Application, Infrastructure, Worker | A command or query handler whose name lacks its role suffix | [Use architectural suffixes](https://litespec.dev/7.0.0/workspace/naming/#use-architectural-suffixes) |
| LS2006 | WebApi | An endpoint whose name does not end in `Endpoint` | [Use architectural suffixes](https://litespec.dev/7.0.0/workspace/naming/#use-architectural-suffixes) |
| LS2007 | Application, Infrastructure, Worker | A reaction or job whose name hides its kind | [Use architectural suffixes](https://litespec.dev/7.0.0/workspace/naming/#use-architectural-suffixes) |
| LS2009 | Application, Infrastructure, Worker, Domain, ReadModels, WebApi | A message part not named after its owner | [Name result parts after their result](https://litespec.dev/7.0.0/workspace/naming/#name-result-parts-after-their-result) |
| LS2012 | Application, Infrastructure, Worker | A handler that throws a forbidden refusal | [Enforce target authorization in the pipeline](https://litespec.dev/7.0.0/core/backend-application/#enforce-target-authorization-in-the-pipeline) |
| LS2016 | Application, Infrastructure, Worker | A handler that takes a pipeline-owned collaborator | [Keep uniqueness out of handlers](https://litespec.dev/7.0.0/core/backend-persistence/#keep-uniqueness-out-of-handlers) |
| LS2018 | Domain, Application, Ports, ReadModels, WebApi | A type outside the file's layer, a Rulebooks type from WebApi or Mcp, or a database context or Entity Framework Core type from Ports | [Follow layer direction in every file](https://litespec.dev/7.0.0/packs/dotnet/architecture/#follow-layer-direction-in-every-file) |
| LS2019 | Every layer | A type declared in another use case folder, the message and result of another use case included | [Keep use case folders isolated](https://litespec.dev/7.0.0/packs/dotnet/architecture/#keep-use-case-folders-isolated) |
| LS2020 | Every layer | A type of another module declared outside its Contracts folder | [Reach another module only through Contracts](https://litespec.dev/7.0.0/packs/dotnet/architecture/#reach-another-module-only-through-contracts) |
| LS2021 | Domain, Application, Infrastructure | A command mediator held outside a reaction or a job, a query mediator held outside a handler, reaction, or job, or an event mediator held outside the platform | [Keep command handlers to load, call, and stage](https://litespec.dev/7.0.0/core/backend-application/#keep-command-handlers-to-load-call-and-stage) |
| LS2022 | Every layer | User code naming the event mediator or an event publisher | [Emit declared integration events after commit](https://litespec.dev/7.0.0/core/backend-application/#stage-declared-module-and-integration-events-in-the-commit) |
| LS2027 | Application | Archive, serialization, or document work in Application | [Produce file formats in Infrastructure](https://litespec.dev/7.0.0/core/backend-architecture/#produce-file-formats-in-infrastructure) |
| LS2028 | Every layer | A public module type outside its Contracts project and the entry type | [Expose only Contracts and the entry point](https://litespec.dev/7.0.0/packs/dotnet/architecture/#expose-only-contracts-and-the-entry-point) |
| LS2029 | Every layer | A file naming another module's query, command, or result outside its role, or a Platform file naming a module identifier | [Follow layer direction in every file](https://litespec.dev/7.0.0/packs/dotnet/architecture/#follow-layer-direction-in-every-file) |
| LS2030 | Every layer | An interface declared in a Contracts project | [Publish only data from each Contracts project](https://litespec.dev/7.0.0/packs/dotnet/architecture/#publish-only-data-from-each-contracts-project) |
| LS2031 | Domain, Contracts | An event type whose name lacks its kind suffix | [Name every event type by its kind](https://litespec.dev/7.0.0/packs/dotnet/naming/#name-every-event-type-by-its-kind) |
| LS2035 | Application, Infrastructure | A generic exception thrown for a null check after a repository or session load | [Map failures to statuses in the global exception handler](https://litespec.dev/7.0.0/packs/dotnet/api/#map-failures-to-statuses-in-the-global-exception-handler) |
| LS2036 | Application, Ports, Infrastructure, WebApi, Worker | A static clock read outside Domain | [Read time from the scoped clock](https://litespec.dev/7.0.0/core/backend-application/#read-time-from-the-scoped-clock) |
| LS2038 | Every layer | A module naming a type of a variant set project | [Read Each Rulebook Through Its Model](https://litespec.dev/7.0.0/core/rulebooks/#read-each-rulebook-through-its-model) |
| LS2039 | Variant set | A branch, loop, switch, call, or throw in a variant set | [Keep Variant Sets Free of Logic](https://litespec.dev/7.0.0/core/rulebooks/#keep-variant-sets-free-of-logic) |
| LS2040 | Every layer | A rulebook key built from a string literal outside a variant set | [Read Rules by Role and Date](https://litespec.dev/7.0.0/core/rulebooks/#read-rules-by-role-and-date) |
| LS2042 | Application, Infrastructure, Worker | A command or query result not named {UseCase}CommandResult or {UseCase}QueryResult | [Name every result after its use case and message kind](https://litespec.dev/7.0.0/workspace/naming/#name-every-result-after-its-use-case-and-message-kind) |
| LS2043 | Application, Infrastructure, Worker | A command or query handler injecting more than six business dependencies | [Keep command handlers to load, call and stage](https://litespec.dev/7.0.0/core/backend-application/#keep-command-handlers-to-load-call-and-stage) |
| LS2045 | Application | A procedural static class in Application that is not an extension-method class | [Keep static helper classes out of Domain](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-static-helper-classes-out-of-domain) |
| LS2052 | Infrastructure | A repository querying another aggregate's root or calling a Domain service | [Stage aggregate writes through repositories](https://litespec.dev/7.0.0/packs/dotnet/persistence/#stage-aggregate-writes-through-repositories) |
| LS2053 | Application, Infrastructure, Worker | A bulk list load with no `Where` predicate | [Project queries directly](https://litespec.dev/7.0.0/core/backend-application/#project-queries-directly) |
| LS2055 | Platform | A Platform file naming a module type or hard-coding a module name | [Name no business identifier in the Platform](https://litespec.dev/7.0.0/packs/dotnet/architecture/#name-no-business-identifier-in-the-platform) |
| LS2056 | WebApi | An MCP tool adapter or `*Mcp*` transport type under WebApi | [Place MCP tool adapters in the Mcp folder](https://litespec.dev/7.0.0/packs/dotnet/api/#place-mcp-tool-adapters-in-the-mcp-folder) |
| LS2061 | Every production layer | A driven port interface off the closed role table (`Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, `Provider`), a `*Port` name, a concrete Ports type outside `Models/`, a Ports `AggregateRoot` parameter, or another architectural suffix type outside its designated folder | [Use architectural suffixes](https://litespec.dev/7.0.0/workspace/naming/#use-architectural-suffixes) |
| LS2062 | Application, Infrastructure, Worker | A handler or repository that calls `SaveChanges` directly | [Commit each command pipeline once](https://litespec.dev/7.0.0/core/backend-persistence/#commit-each-command-pipeline-once) |
| LS2064 | Application | An input validator that holds outer-layer dependencies or declares no rules | [Separate input validation from invariants](https://litespec.dev/7.0.0/core/backend-application/#separate-input-validation-from-invariants) |
| LS2066 | Infrastructure | An aggregate persistence configuration that omits optimistic concurrency | [Version every stored aggregate](https://litespec.dev/7.0.0/core/backend-persistence/#version-every-stored-aggregate) |
| LS2067 | Every layer | A `SaveChanges`/commit call outside the single Platform commit post-handler | [Commit each command pipeline once](https://litespec.dev/7.0.0/core/backend-persistence/#commit-each-command-pipeline-once) |
| LS2068 | Every production layer | Production code that creates a raw `HttpClient` or omits an HTTP client resilience policy | [Enforce every claimed layer to equal depth](https://litespec.dev/7.0.0/core/principles/#enforce-every-claimed-layer-to-equal-depth) |
| LS2076 | Application | Application code resolving services manually, parsing literal identities, reading random generators or system time zones, writing permission literals, or throwing `InvalidOperationException` | [Build collaborators through the container](https://litespec.dev/7.0.0/core/backend-application/#build-collaborators-through-the-container) |
| LS2080 | Domain | Domain code references a clock port or reads system time directly | [Rule](https://litespec.dev/7.0.0/core/backend-domain/#pass-nondeterministic-values-into-domain) |
| LS2083 | Domain | Domain type models an append-only history or audit entry inside the write model | [Rule](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-domain-free-of-outer-layer-concerns) |
| LS2084 | Domain | Domain type leaks persistence revision/version parameters, base properties, or conflict exceptions | [Rule](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-domain-free-of-outer-layer-concerns) |
| LS2086 | Application | Command or query handler injects IAccessAuthorizer or IAuditTrail directly | [Rule](https://litespec.dev/7.0.0/packs/dotnet/architecture/#follow-layer-direction-in-every-file) |
| LS2089 | Contracts | Contracts integration event exposes a Domain type or personal data field name | [Rule](https://litespec.dev/7.0.0/packs/dotnet/architecture/#reach-another-module-only-through-contracts) |
| LS2090 | Every layer | Raw storage literal or SQL outside sanctioned Persistence slots | [Rule](https://litespec.dev/7.0.0/packs/dotnet/persistence/#stage-aggregate-writes-through-repositories) |
| LS2093 | Module | Hand-written BackgroundService or IHostedService loop in a module project | [Rule](https://litespec.dev/7.0.0/core/backend-application/#issue-per-record-work-from-a-job) |
| LS2095 | Domain | Serialization or persistence attribute in Domain code | [Rule](https://litespec.dev/7.0.0/packs/dotnet/domain/#keep-domain-free-of-outer-layer-concerns) |
| LS2098 | Application, Domain | A `file`-scoped helper type smuggled into Application or Domain | [Match C# files and primary types](https://litespec.dev/7.0.0/packs/dotnet/naming/#match-c-files-and-primary-types) |
| LS2099 | Application, Domain | A nested type declared inside a handler or repository interface | [Match C# files and primary types](https://litespec.dev/7.0.0/packs/dotnet/naming/#match-c-files-and-primary-types) |
| LS2100 | Application | A command or query handler exceeding 20 statements, cyclomatic complexity 4, or containing an imperative loop | [Bound handlers to thin orchestration budgets](https://litespec.dev/7.0.0/core/backend-application/#bound-handlers-to-thin-orchestration-budgets) |
| LS2101 | Application | A query handler injecting a write-side repository instead of `IReadSession` | [Project queries directly](https://litespec.dev/7.0.0/core/backend-application/#project-queries-directly) |
| LS2102 | Application | A retired `ContextLoader` or `IMessageContext` pattern | [Bound handlers to thin orchestration budgets](https://litespec.dev/7.0.0/core/backend-application/#bound-handlers-to-thin-orchestration-budgets) |
| LS2103 | Domain, Application, Infrastructure | A module type placed in a retired technical bucket folder (`ValueObjects/`, `Values/`, `Entities/`, `Application/Settings/`, `Persistence/Maps/`, `Persistence/Repositories/`) | [Organize code by module, aggregate, and use case](https://litespec.dev/7.0.0/core/backend-architecture/#organize-code-by-module-aggregate-and-use-case) |
| LS2104 | Infrastructure | A module-root `Options/` class that is not `public sealed` or lacks `public const string SectionName` | [Bind every keyed setting in one options class](https://litespec.dev/7.0.0/packs/dotnet/config/#bind-every-keyed-setting-in-one-options-class) |
| LS2105 | Domain, Application | A concrete payment processor vendor name inside Domain or Application | [Point dependencies inward](https://litespec.dev/7.0.0/core/backend-architecture/#point-dependencies-inward) |
| LS3001 | Every production layer | An asynchronous method whose name does not end in `Async` | [Reveal asynchrony and cancellation in operation names](https://litespec.dev/7.0.0/workspace/naming/#reveal-asynchrony-and-cancellation-in-operation-names) |
| LS3002 | Every production layer | A `CancellationToken` parameter that is not last or not named `cancellationToken` | [Put the cancellation token last](https://litespec.dev/7.0.0/packs/dotnet/naming/#put-the-cancellation-token-last) |
| LS3003 | Every production layer | A C# file whose name differs from its primary top-level type | [Match C# files and primary types](https://litespec.dev/7.0.0/packs/dotnet/naming/#match-c-files-and-primary-types) |
| LS3004 | Every production layer | A concrete class with no derived type that is not sealed | [Keep implementation style consistent](https://litespec.dev/7.0.0/packs/dotnet/naming/#keep-implementation-style-consistent) |
| LS3005 | Every production layer | A class or struct declaring a primary constructor | [Avoid primary constructors on classes and structs](https://litespec.dev/7.0.0/workspace/naming/#avoid-primary-constructors-on-classes-and-structs) |
| LS3006 | Every production layer | A method or record past its parameter budget | [Keep implementation style consistent](https://litespec.dev/7.0.0/packs/dotnet/naming/#keep-implementation-style-consistent) |
| LS3007 | Every production layer | A member past its nullable parameter budget | [Keep implementation style consistent](https://litespec.dev/7.0.0/packs/dotnet/naming/#keep-implementation-style-consistent) |
| LS3008 | Every production layer | A member declaring more than one boolean parameter | [Keep implementation style consistent](https://litespec.dev/7.0.0/packs/dotnet/naming/#keep-implementation-style-consistent) |
| LS3010 | Every production layer outside the Kernel | A production type or folder using a banned vague name such as Helper, Manager, Util, Common, Shared, Coordinator, or a Factory suffix | [Name every folder and type for its reason](https://litespec.dev/7.0.0/packs/dotnet/naming/#name-every-folder-and-type-for-its-reason) |
| LS3011 | Every production layer | A non-generated C# file declaring zero types (outside `AssemblyInfo.cs`, `GlobalUsings.cs`, and assembly-attribute/global-using files) | [Match C# files and primary types](https://litespec.dev/7.0.0/packs/dotnet/naming/#match-c-files-and-primary-types) |
| LS4001 | Test | A test method that contains no assertion | [Prove Each Scenario Through the Public Boundary](https://litespec.dev/7.0.0/quality/testing/#prove-each-scenario-through-the-public-boundary) |
| LS4007 | Test | A test containing a literal tautology or negated refusal assertion | [Prove Each Scenario Through the Public Boundary](https://litespec.dev/7.0.0/quality/testing/#prove-each-scenario-through-the-public-boundary) |
| LS5009 | Domain, Application, Infrastructure, WebApi | Two permission records generating one constant name | [Generate runtime values from the records](https://litespec.dev/7.0.0/packs/dotnet/stack/#generate-runtime-values-from-the-records) |
| LS5011 | Every layer | A message two marked handlers serve with different use cases | [Point code and tests up to records](https://litespec.dev/7.0.0/core/system/#point-code-and-tests-up-to-records) |
| LS5012 | Domain, Application, Infrastructure, WebApi | A permission granting a role no record declares | [Generate the registry, permissions, and roles from the records](https://litespec.dev/7.0.0/packs/dotnet/stack/#generate-the-registry-permissions-and-roles-from-the-records) |
| LS5015 | Every layer | A source file inside a claimed root (`src`, `Hosts`, or a module root) that resolves to no architecture layer, or a declared `LiteSpecLayer` that names no known layer | [Check resolved semantics and fail loudly on unknown shapes](https://litespec.dev/7.0.0/core/designing/#check-resolved-semantics-and-fail-loudly-on-unknown-shapes) |
| LS5017 | Application | A top-level Application-classified type without a recognized role suffix outside exempt folders (`Contexts` is not exempt) | [Check resolved semantics and fail loudly on unknown shapes](https://litespec.dev/7.0.0/core/designing/#check-resolved-semantics-and-fail-loudly-on-unknown-shapes) |

### Change a Rule's Severity

Every rule reports an error by default, so a finding fails the build. To lower a rule, set its severity in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.LS1011.severity = warning
dotnet_diagnostic.LS3004.severity = none
```

A project that sets a Standard aside records a waiver citing the provision, as the [LiteSpec model page](https://litespec.dev/7.0.0/core/model/) describes.

## Coexistence with LiteBus.Analyzers

LiteSpec.Analyzers runs alongside `LiteBus.Analyzers` `8.2.0+`. LiteBus's `LB1032` flags a keyed `ICommand<TResult>` that omits `ReplayResult = true`, and LiteBus `8.2.0` startup validation (`EnableIdempotency`, `RequireDistinctHandlerSimpleNames`) rejects duplicate handler simple names and unconfigured idempotency at host startup. Keep both packages enabled: LiteSpec owns layering, naming, and traceability, while LiteBus owns mediation and handler shape.

## Limits

The rules judge only the files the layer rules can place. Read [How a File Gets Its Layer](#how-a-file-gets-its-layer) before you treat a rule's silence on a file as approval.
