# .NET Architecture

**Stack:** dotnet
**Concern:** application

This page states how a .NET 11 backend fills the Kernel, the Platform, modules, rulebook models, and hosts. It is for developers who place types, projects, and folders in a LiteSpec backend. A type in the wrong project breaks the build, so each project has one job and the compiler holds the line.

## Concepts

A module is one business capability in one project: its domain, its use cases, its adapters, and its endpoints live together. The Kernel carries the business values every module shares, and the Platform carries the technical services every module reuses. A host picks the modules that run in one process and wires them in a visible order.

```text
apps/api/src/
  {Product}.Kernel/               business values shared by every module
  {Product}.Platform/             technical services shared by every module
  Modules/
    {Product}.Spending/
      SpendingModule.cs           optional hand-written partial hook file only
      SpendingModule.generated.cs generated entry partial file at the module root
      Domain/Expenses/            the Expense aggregate, with Policies/ for its pure single-aggregate rules
      Application/UseCases/Expenses/SubmitExpense/
      Application/Startup/        module startup validators
      Ports/ReceiptPdfGateway/    IReceiptPdfGateway.generated.cs with its signature types in Models/
      Infrastructure/ReceiptPdfGateway/  the adapter with its wire types in Models/
      WebApi/Expenses/SubmitExpense/
    {Product}.Spending.Contracts/ public data of the module, grouped by aggregate
      Expenses/                   ExpenseId.generated.cs, Events/ExpenseReimbursedModuleEvent.generated.cs, ReadExpense/
  Rulebooks/
    {Product}.Travel/             one model project per rulebook
    {Product}.Travel.Germany/     one set project per variant
  Hosts/
    {Product}.WebApi/Program.cs   AddPlatform, AddModules, endpoint map
    {Product}.Worker/Program.cs   the same modules with jobs and the outbox
```

The Spending module shows the shape: the optional `SpendingModule.cs` hook file, its `SpendingModule.generated.cs` partial beside it, and the project file alone sit at the module root, and each other generated module-level file sits in its explicit home in its layer folder. The Expense aggregate lives in `Domain/Expenses`, the SubmitExpense use case fills `Application/UseCases/Expenses/SubmitExpense` and `WebApi/Expenses/SubmitExpense`, and other modules read it through `{Product}.Spending.Contracts/Expenses` with its facts in `Expenses/Events/`.

```csharp
// Hosts/Claimwick.WebApi/Program.cs
builder.Services.AddPlatform();
builder.Services.AddModules(new SpendingModule(), new ReportingModule());
app.MapEndpoints();
```

### What Each Project Holds

The Kernel holds the shared business vocabulary: money, typed identifiers, the aggregate root, domain events, domain exceptions, and the audit vocabulary. It points at the base class library and groups its files into `Domain`, `Values`, and `Auditing` with no files at its root. A technical file in the Kernel pulls its libraries into every module, so such files live in the Platform instead.

The Platform holds the technical base in one place: store setup with its serializer and converters, messaging with its outbox and dispatch, access with its guards and composable policies, HTTP with its endpoint discovery and refusal mapping, the rulebook loader, and the module contract. It names tenants and actors, while each business identifier stays with the module that owns its aggregate. A module adds its stored types, discriminators, policies, and routes to the platform registries, and the platform builds one serializer, one guard check, one converter set, and one endpoint map from those additions.

### How a Module Fills Its Folders

Each module project centers on its generated entry type in `{Module}Module.generated.cs` at the module root, a public partial class that implements `IModule`, registers what the module holds, and declares `partial void ConfigureCustomAdapters(...)`. The optional hand-written `{Module}Module.cs` at the module root implements that one hook and holds no other file beside its generated partial and the project file.

No `Generated/` folder sits at a module root: module wiring sits in `Application/Startup/`, telemetry wiring in `Application/Telemetry/`, permissions in `Application/Security/`, refusal codes in `Application/Refusals/`, refusal fields in `WebApi/Refusals/`, outbox wiring and event decisions in `Infrastructure/Messaging/`, the persistence registry and store JSON configuration in `Infrastructure/Persistence/`, transitions in `Domain/{Aggregates}/States/`, and closed sets in `Domain/Values/` or `Domain/Rulebooks/`. Under each aggregate, `Events/`, `Exceptions/`, `States/`, and `Identifiers/` are flat and generated-only with zero subfolders and zero hand-written files, each complex payload part is a standalone top-level `sealed class` file beside its owner with zero nested types, and `Values/` is either flat or one level of declared PascalCase concept subfolders whose namespace suffix matches the folder.

Hosts and scanners use that entry as their assembly marker, so handlers, endpoints, and adapters stay internal. The sibling Contracts project carries the public data beside the module, grouped by aggregate.

Namespaces track folders from the product name down, with each project name as its own root namespace. Aggregate folders use the plural, so `Domain/Expenses` holds the `Expense` type and `Application/Expenses/SubmitExpense` holds its command, handler, and result without shadowing the type. The record tree maps to the code tree by dropping typed container folders and turning names into PascalCase, while module-level reads drop the aggregate segment in each layer. A file flat in `Values/` declares a namespace ending in `Values` with no concept suffix, a file in `Values/{Concept}/` declares a namespace ending in `Values.{Concept}`, and the folder and namespace never diverge.

Layer folders show the role of each file: `Domain` for aggregates, `Application` for use cases, `ReadModels/` for read models, `Ports` for driven ports, `Infrastructure` for adapters and store code, `WebApi` for endpoints, and `Mcp` for tool adapters beside `WebApi`. Domain reads the rulebook model lookups directly instead of copying rule rows into per-aggregate copies. Reactions sit in `Application/Reactions/On{Fact}/` with one `<Action>On{Fact}EventHandler.cs` per handler, jobs sit in `Application/Jobs/{Job}/`, and process orchestrators sit in `Application/Processes/{Process}/` as sealed generated `<Process>ProcessOrchestrator.generated.cs` with `<Process>ProcessState.cs`. Notifications sit in `Application/Notifications/{Notification}/` with their sealed generated payload, deduplication key and dispatcher files and no hand-written partial companion for any of them. Read models sit in the top-level `ReadModels/` folder, one plural folder per model with its document, optional key, `Projections/`, and optional reader.

Every type under `Domain/<Plural>/` starts with the aggregate root name, every rare service in `Domain/Services/` is a flat `{Concept}DomainService.cs` file with no concept subfolder and no `Models/` subfolder, and every exception in `Domain/<Plural>/Exceptions/` is a sealed generated `{Root}{Refusal}DomainException.generated.cs` file in that flat generated-only folder with zero subfolders and zero hand-written files. Module-level use cases sit under `Module/` at the same depth as aggregate use cases in each serving layer, and each use-case root holds only its actor files with message parts in `Inputs/` or `Requests/` and result parts in `Outputs/` or `Responses/`. Each port interface is a sealed generated `I{Port}.generated.cs` file, and module-level startup validators sit in `Application/Startup/`.

The module record lists the modules it builds on in `dependsOn`, covering Contracts references, `queries` and `commands` edges, and reactions to published facts. The graph of those edges stays acyclic: a cycle points to a concept split across two modules, and the fix places the concept in one of them. Contracts references follow the same direction, with module projects pointing at Contracts projects instead of each other.

### How Hosts and Variant Sets Fit

Each `Program.cs` wires one process: transport setup, then `AddPlatform`, then `AddModules` with the modules of that host, then the endpoint map. Two hosts share wiring through the platform instead of a folder beside the modules. A WebApi host can also compose the recurring-job scheduler and outbox processor; a separate Worker host remains available when background work needs its own process. Endpoints without a use case folder, such as protocol endpoints, static assets, and development-only tooling, live in the host project with their marks.

Each rulebook compiles as one model project with one set project per variant under `Rulebooks`, with subject folders mirrored between model and sets. Claimwick compiles `Claimwick.Travel` with `Germany` and `Netherlands` sets, each repeating the `PerDiem` and `Mileage` folders of the model. Modules point at the model, sets point at their model and the Kernel, and hosts point at the sets they register at startup.

```csharp
services.AddTravel(x => x.Add<Germany>().Add<Netherlands>());
```

### Where the Names Come From

Kernel, Platform, and Port shorten earlier patterns to what each project holds, and [Lineage](../../learn/lineage.md#kernel-platform-and-port) states the sources and the names set aside.

### Module Entry, Platform, and Multi-Trigger Folders

The generated `IModule` entry type at the module root beside its hand-written hook file carries a bare `module/<id>` mark as `ModuleEntry`, written as `<implements>module/<id></implements>`. The `Platform` is a technical classification, while the `Kernel` is exempt from the module and aggregate placement rules that govern product code. A reaction that answers several triggers lives in a multi-trigger `On{Fact}/` folder under `Application/Reactions/`, one folder per fact it answers. A port name is `{Capability}{Role}` with `{Role}` one of `Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, or `Provider`; a `*Port` suffix, a bare noun, and a plural suffix stay forbidden.

## Standards

### Keep Closed Folder Sets at Every Level

**ID:** `litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each level of the Kernel, Platform, and module projects MUST hold only the folders the closed set table in this section allows.

**Rationale:** A closed set of folders keeps each level predictable: a reader finds the same folders in every module, and review turns away the rest. Product-wide values sit in the Kernel, product-wide services sit in the Platform, and cross-module data sits in each Contracts project. Module folders track record homes, with one plural aggregate folder and one folder per use case inside each serving layer, plus one folder per module-level read.

At a module project root only the optional `{Module}Module.cs` partial hook file, its `{Module}Module.generated.cs` partial file, and the project file sit beside the folders. No `Generated/` folder sits at a module root: each generated module-level file sits in its explicit home named in the table below. The plural aggregate folder keeps the aggregate type visible in every namespace instead of hiding it behind a singular namespace, and the code mirrors the records so a reader moves between a record folder and its code folder by the same names.

Reactions sit in `Application/Reactions/On{Fact}/` with `<Action>On{Fact}EventHandler.cs` handlers, jobs in `Application/Jobs/{Job}/`, and each read model sits in the top-level `ReadModels/` folder of the module that declares it. A record at `modules/{module}/aggregates/{aggregates}/use-cases/{use-case}` maps to `Application/UseCases/{Aggregates}/{UseCase}/` and `WebApi/{Aggregates}/{UseCase}/`, with typed container folders dropped and names in PascalCase, while a module-level use case maps to `Application/UseCases/Module/{UseCase}/`, `WebApi/Module/{UseCase}/`, and `Mcp/Module/{UseCase}/`. Each module keeps its own project under `Modules/`; no project groups several modules into one modules project.

**Example:**

| Level | Allowed folders |
|:---|:---|
| Kernel project root | `Domain/`, `Values/`, `Auditing/`; no files |
| Platform project root | `Persistence/`, `Messaging/`, `Access/`, `Http/`, `Rulebooks/`, `Mcp/`, `Modules/`; no files; inside a capability past 12 files, one folder per sub-area. `Rulebooks/` keeps its loader and registry at its root and groups rulebook types into one folder per sub-area of its own naming |
| Platform `Persistence/Migrations/` | reviewed versioned EF Core migrations and the model snapshot; files only |
| `Modules/` folder | one project folder per declared module, and one Contracts project folder per declared module |
| `Rulebooks/` folder | one model project folder per rulebook and one set project folder per variant of a model the folder holds; no files |
| Model or set project root | one folder per subject, mirrored in each set of the model |
| Module project root | `Domain/`, `Application/`, `ReadModels/`, `Ports/`, `Infrastructure/`, `WebApi/`, `Mcp/`, the optional `{Module}Module.cs` partial hook file, its `{Module}Module.generated.cs` partial file, and `{Product}.{Module}.csproj`; `ReadModels/` only when the module declares a read model; no `Generated/` folder and no other files or folders |
| Module `Application/Telemetry/` | the sealed generated `{Module}TelemetryWiring.generated.cs` file only; files only |
| Module `Application/Security/` | the sealed generated `{Module}Permissions.generated.cs` file only; files only |
| Module `Application/Refusals/` | the sealed generated `{Module}RefusalCodes.generated.cs` file only; files only |
| Module `WebApi/Refusals/` | the sealed generated `{Module}RefusalFields.generated.cs` file; files only |
| Contracts project root | one folder per aggregate with anything public, in the plural, and one folder per public module-level query; no files |
| Contracts project `{Aggregates}/` | the aggregate identifier when another module carries it, the types facts or messages of more than one aggregate carry when the aggregate owns the concept, one `Events/` folder for facts about the aggregate another module consumes, and one folder per public query or public command of that aggregate; no other files |
| Contracts project `{Aggregates}/Events/` | the sealed generated `<Root><Fact>ModuleEvent.generated.cs` files of the facts about the aggregate another module consumes, flat and generated-only with zero subfolders and zero hand-written files, with each complex payload part as its own standalone top-level `sealed class` file beside its event file and zero nested types in any event or payload file; no `On{Fact}/` folder in the Contracts project, no `Models/` subfolder, and no other files or folders |
| Contracts project `{Aggregates}/{UseCase}/` and each `Module/{UseCase}/` folder | the message, its result, and the `Inputs/` and `Outputs/` subfolders for message and result parts when the use case holds them; no other files or folders |
| Module `Domain/` | one folder per declared aggregate, in the plural, `Values/` when two aggregates of the module share a domain value, `Rulebooks/` when the module holds tables only it reads, and `Services/` when it holds a domain service whose calculation spans its aggregates; no files |
| Module `Domain/Rulebooks/` | the dated static rule data only this module reads, with no interfaces and no dependency injection; files only |
| Module `Domain/Services/` | the rare stateless domain services whose calculation spans aggregates of the module with no owning aggregate, flat as `{Concept}DomainService.cs` files only, at most 5 per module; no concept subfolders, no `Models/` subfolder, and no file beside a service |
| Module `Domain/{Aggregates}/` | the hand-written root file `{Root}.cs` implementing each generated `partial void {Act}Body(...)` hook, the generated root file `{Root}.generated.cs` declaring those hooks, the repository interface `I{Root}Repository.cs` as the aggregate's only store interface, `States/`, `Entities/`, `Values/`, `Policies/`, `Events/`, `Exceptions/`, `Identifiers/`, and `UseCases/`; every type starts with `{Root}` and the repository interface starts with `I{Root}`; no other files or folders. An aggregate of 10 or fewer files may omit `UseCases/` and any empty grouping folder |
| Module `Domain/{Aggregates}/States/` | flat and generated-only with zero subfolders and zero hand-written files: the sealed generated file `States/{Root}State.generated.cs` holding the abstract `{Root}State` record, one standalone top-level sealed record file per state case split across files, the standalone top-level `sealed class` payload files for the parts a case carries with `[JsonPropertyName]` and `[JsonInclude]` on their properties, and the sealed generated `{Root}Transitions.generated.cs` file for the aggregate; every state case file ends in `State.generated.cs` and starts with `{Root}`, each payload file starts with `{Root}` and names its state case before its part, and no file holds a nested type; files only |
| Module `Domain/{Aggregates}/Entities/` | the child entities deriving from `Entity<TId>`, each file starting with `{Root}`; files only; omit when the aggregate has none. Creation inputs and display contexts belong in `Values/`, not here |
| Module `Domain/{Aggregates}/Values/` | the immutable value objects and closed-set record hierarchies, each file starting with `{Root}`, either flat files only with a namespace ending in `Values` or one level of PascalCase concept subfolders only with a namespace ending in `Values.{Concept}` matching the folder, where a concept subfolder appears only when declared in `conceptGroups` or past the grouping threshold, never deeper than one level, and never mixed flat and subfolder files in the same aggregate unless its record declares that layout. Sealed generated `{Set}ClosedSet.generated.cs` files for the module sit in `Domain/Values/`, or in `Domain/Rulebooks/` when the set home is a rulebook |
| Module `Domain/{Aggregates}/Policies/` | pure single-aggregate domain rule types named `{Root}{Concept}Policy.cs`, each file starting with `{Root}`; files only |
| Module `Domain/{Aggregates}/Events/` | the sealed generated immutable domain event `sealed class` types with explicit constructors and `{ get; init; }` properties and no primary constructor; every event file ends in `DomainEvent.generated.cs` and starts with `{Root}`, each complex payload part sits in its own standalone top-level `sealed class` file starting with `{Root}` beside its event, flat and generated-only with zero subfolders, zero hand-written files, no `Models/` subfolder, and zero nested types in any event or payload file; no other files or folders |
| Module `Domain/{Aggregates}/Exceptions/` | one sealed generated `DomainException` subclass per refusal rule; every file ends in `DomainException.generated.cs` and starts with `{Root}`; flat and generated-only with zero subfolders and zero hand-written files, no concept subfolders and no hand-written companion |
| Module `Domain/{Aggregates}/Identifiers/` | the sealed generated `{Root}Id.generated.cs` typed identifier file; flat and generated-only with zero subfolders and zero hand-written files and no hand-written companion |
| Module `Domain/{Aggregates}/UseCases/` | one folder per use case declared under that aggregate, in the exact PascalCase name of the use case; no files |
| Module `Domain/{Aggregates}/UseCases/{UseCase}/` | the partial file `{Root}.{UseCase}.cs` and the input records only that use case reads; files only |
| Module `Application/` | `UseCases/`, `Reactions/`, `Jobs/`, `Processes/`, `Notifications/`, `Settings/`, `Startup/`, `Telemetry/`, `Security/`, `Refusals/`, each omitted when empty; no other files or folders |
| Module `Application/UseCases/` | one folder per use case declared under an aggregate the module owns, in `{OwnAggregates}/{UseCase}/`, and one folder per module-level use case, in `Module/{UseCase}/`; no files and no depth-1 verbs beside aggregate folders |
| Module `Application/UseCases/{OwnAggregates}/{UseCase}/` and each `Module/{UseCase}/` | the use-case root holds only the sealed generated handler and validator files, the optional hand-written `{UseCase}Handler.cs` partial hook file that exists only when the use-case record sets `customHandler: true`, the optional hand-written `{UseCase}Validator.cs` partial hook file, and the optional hand-written `{UseCase}Mappings.cs` file that exists only when the use-case record sets `customHandler: true`; the message and its parts live in `Inputs/`, the result and its parts in `Outputs/`, the sealed generated `{UseCase}Parser.generated.cs` lives in `Parsers/` when the use case carries a parser, and pipeline definitions in an optional `Definitions/` subfolder; no other files or folders |
| Module `Application/Reactions/` | one `On{Fact}/` folder per fact the module answers; no files |
| Module `Application/Reactions/On{Fact}/` | the `<Action>On{Fact}EventHandler.cs` files of every handler answering that fact, for local, cross-module, notification, and external-system reactions; no other files or folders |
| Module `Application/Jobs/` | one `{Job}/` folder per recurring scheduled job; no files |
| Module `Application/Jobs/{Job}/` | `{Job}Job.cs`, `{Job}Schedule.cs`, and the optional `{Job}Selection.cs`; no other files or folders |
| Module `Application/Processes/` | one `{Process}/` folder per process record the module drives; no files |
| Module `Application/Processes/{Process}/` | the sealed generated `<Process>ProcessOrchestrator.generated.cs` driving the process steps with `<Process>ProcessState.cs`, with one file per step handler where the orchestrator splits them; every file ends in `ProcessOrchestrator.generated.cs` or `ProcessState.cs`; files only |
| Module `Application/Notifications/` | one `{Notification}/` folder per notification the module sends, and the generated `NotificationRegistry.generated.cs`; no other files |
| Module `Application/Notifications/{Notification}/` | `{Notification}Notification.generated.cs`, `{Notification}NotificationDeduplicationKey.generated.cs`, and `{Notification}NotificationDispatcher.generated.cs`, each sealed and non-partial with no hand-written companion; files only |
| Module `Application/Settings/` | the module options class; no other files |
| Module `Application/Startup/` | module startup validators that read domain rules and module options, plus the sealed generated `{Module}ModuleWiring.generated.cs` file; files only, with no use-case behavior |
| Module `Ports/` | one folder per driven port of the module; no files |
| Module `Ports/{Port}/` | the sealed generated interface `I{Port}.generated.cs`, where `{Port}` is `{Capability}{Role}` and `{Role}` is one of `Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, or `Provider`, and `Models/` holding every signature type the interface names; a `*Port` suffix, a bare noun, and a plural suffix are forbidden for `{Port}`, and no `*PortException.cs` file sits at the port root; no other files at the root |
| Module `Ports/{Port}/Models/` | every sealed generated signature type the interface names, each starting with `{Port}` and named `*.generated.cs`, with one level of concept subfolders past 10 files; no nested types and no store or Entity Framework types |
| Module `Infrastructure/` | `Persistence/`, `Messaging/`, `Pipeline/`, one folder per port the module implements |
| Module `Infrastructure/Messaging/` | the module's message pipeline pieces: the domain-to-module event mapping, audit writers, and the resolvers and mappers the module registers into the message pipeline, plus `{Module}OutboxWiring.generated.cs` and `{Module}EventDecisions.generated.cs`; files only |
| Module `Infrastructure/Pipeline/` | the module's HTTP pipeline pieces serving no single use case: middleware, authorization conditions, authentication handlers; files only, past 12 files one folder per protocol holding that protocol's wire types beside its pieces, with an optional `Models/` subfolder under each protocol folder. A protocol endpoint that serves one use case sits in that use case's `WebApi/{Aggregates}/{UseCase}/` folder |
| Module `Infrastructure/{Port}/` | the adapter class named `{Tech}{Port}Adapter.cs` and ending in `Adapter`, its options class `{Adapter}Options.cs`, the optional `<Port>*AdapterException.cs`, `Models/`, and adapter collaborator files beside the adapter; several adapters of one port sit side by side. `Parts/` is not allowed |
| Module `Infrastructure/{Port}/Models/` | the external system's wire types: requests, responses, file records |
| Module `Infrastructure/Persistence/` | `{Module}ModelConfiguration.cs`, `{Module}StoreConfiguration.cs`, the sealed generated `{Module}PersistenceRegistry.generated.cs` file, and `{Module}StoreJsonConfiguration.generated.cs` when store JSON configuration is emitted, one folder per owned aggregate with a repository, one `ReadModelMappings/` folder when the module declares read models, one `Settings/` folder for thin dated-settings store entities, and project-declared `Upgrades/`; no other files |
| Module `Infrastructure/Persistence/Settings/` | the thin dated-settings store entities; files only |
| Module `Infrastructure/Persistence/{Aggregates}/` | the sealed generated `{Root}Repository.generated.cs` repository implementation and `{Root}Configuration.generated.cs` configuration, stored documents, EF Core configuration, hybrid JSON and indexed-column mappings, and value converters; project-declared upgrades live in `Upgrades/` |
| Module `Infrastructure/Persistence/ReadModelMappings/{Plural}/` | the sealed generated `<Name>ReadModelConfiguration.generated.cs` with SQL indexes and the optional `<Name>ReadModelReader.cs`; no event handler files; files only |
| Module `WebApi/` | the aggregate use case folders and `Module/` folders of use cases reached over HTTP |
| Module `WebApi/{Aggregates}/{UseCase}/` and each `Module/{UseCase}/` | only the sealed generated `{UseCase}Endpoint.generated.cs` at the root; no other files at the root |
| Module `WebApi/{Aggregates}/{UseCase}/Requests/` and each `Module/{UseCase}/` `Requests/` | the inbound bindings of that use case: `{UseCase}Route.generated.cs` with `[FromRoute]` properties only, `{UseCase}QueryString.generated.cs` with `[FromQuery(Name = "camelCase")]` properties only, `{UseCase}Request.generated.cs`, and `{UseCase}Request<Part>.generated.cs`; never `*Filter` and never `*Request` for GET query strings; one top-level type per file in a namespace ending in `Requests`; concept subfolders past 10 files |
| Module `WebApi/{Aggregates}/{UseCase}/Responses/` and each `Module/{UseCase}/` `Responses/` | the top-level `{UseCase}Response.generated.cs` and all `{UseCase}Response<Part>.generated.cs`; one top-level type per file in a namespace ending in `Responses`; concept subfolders past 10 files |
| Module `Mcp/` | the aggregate use case folders and `Module/` folders of tools reached through MCP |
| Module `Mcp/{Aggregates}/{UseCase}/` and each `Module/{UseCase}/` | only the sealed generated `{UseCase}McpTool.generated.cs`, with the optional `Inputs/` and `Outputs/` subfolders for tool input and output parts; no other files or folders; no tool code in `WebApi/` |
| Module `Application/UseCases/{OwnAggregates}/{UseCase}/Inputs/` and each `Module/{UseCase}/Inputs/` | the top-level sealed generated `{UseCase}Command.generated.cs` or `{UseCase}Query.generated.cs` with all input sub-parts, one top-level type per file in a namespace ending in `Inputs`; concept subfolders past 10 files |
| Module `Application/UseCases/{OwnAggregates}/{UseCase}/Outputs/` and each `Module/{UseCase}/Outputs/` | the top-level sealed generated `{UseCase}CommandResult.generated.cs` or `{UseCase}QueryResult.generated.cs` with all output sub-parts, one top-level type per file in a namespace ending in `Outputs`; concept subfolders past 10 files |
| Module `Application/UseCases/{OwnAggregates}/{UseCase}/Definitions/` and each `Module/{UseCase}/Definitions/` | the sealed generated pipeline definition classes of that use case, holding `{UseCase}(Command|Query)(Audit|Authorization|Idempotency|Tenancy)Definition.generated.cs`, one top-level type per file in a namespace ending in `Definitions`; files only |
| Module `Application/UseCases/{OwnAggregates}/{UseCase}/Parsers/` and each `Module/{UseCase}/Parsers/` | the sealed generated `{UseCase}Parser.generated.cs` file of that use case when it carries a parser; files only |
| Module `ReadModels/` | one folder per declared read model of the module, in the plural; created only in modules that declare a read model; no files |
| Module `ReadModels/{Plural}/` | the flat read-model document `<Name>ReadModel.cs`, the optional composite key `<Name>ReadModelKey.cs`, and the optional reader interface `I<Name>ReadModelReader.cs`; no `Models/` subfolder; no other files at the root |
| Module `ReadModels/{Plural}/Projections/` | the pure projections `<Name>On{Fact}Projection.cs` of that read model; created only when the model follows a source event |
| Contracts project `{Aggregates}/{UseCase}/Inputs/` and each public module-level query `Inputs/` | the public message input sub-types of that use case, one top-level type per file in a namespace ending in `Inputs`; no other files or folders |
| Contracts project `{Aggregates}/{UseCase}/Outputs/` and each public module-level query `Outputs/` | the public message and result sub-types of that use case, one top-level type per file in a namespace ending in `Outputs`; no other files or folders |
| Platform `Mcp/` | the shared MCP plumbing; files only |
| Each use case folder holding its message, result, handler, validator, parser, mapping, and definitions, and each folder under `Reactions/`, `Jobs/`, `Processes/`, `Notifications/`, `Settings/`, `Startup/`, `Telemetry/`, `Security/`, and `Refusals/` | Files only, except `Inputs/`, `Outputs/`, `Requests/`, `Responses/`, `Parsers/`, and `Definitions/` subfolders where the rows above allow them, each created only when it holds a part |

```text
{Product}.Kernel/
  Domain/      the aggregate base, the domain event marker, the domain exceptions
  Values/      money, the typed id marker
  Auditing/    the audit vocabulary
{Product}.Platform/
  Persistence/  Messaging/  Access/  Http/  Rulebooks/  Mcp/  Modules/
  Mcp/                   shared MCP plumbing
Modules/{Product}.Spending/   SpendingModule.cs (optional partial hook file), SpendingModule.generated.cs beside it, and the project file alone at the root
  Domain/
    Expenses/            Expense.cs  Expense.generated.cs  IExpenseRepository.cs  Identifiers/  States/  Entities/  Values/  Policies/  Events/  Exceptions/  UseCases/
    Expenses/UseCases/SubmitExpense/  Expense.SubmitExpense.cs with the inputs only it reads
  Application/
    UseCases/Expenses/SubmitExpense/  handler and validator at the root, with Inputs/, Outputs/, and Definitions/
    Reactions/OnExpenseSubmitted/     SendApproverRemindersOnExpenseSubmittedEventHandler.cs
    Jobs/EraseExpiredPersonalData/    EraseExpiredPersonalDataJob.cs with its schedule and selection
    Notifications/ExpenseSubmitted/  the generated notification, deduplication key, and dispatcher files, with NotificationRegistry.generated.cs beside them
    Startup/             validators that read domain rules and module options, plus SpendingModuleWiring.generated.cs
    UseCases/Module/ReadExpenseDirectory/  a module-level query under Module/ at uniform depth
  ReadModels/
    ReimbursedExpenses/    a read model of published facts with its document and Projections/
  Ports/
    ReceiptPdfGateway/   IReceiptPdfGateway.generated.cs with its signature types in Models/
  Infrastructure/
    Persistence/Expenses/  the repository with its stored documents and mapping
    Messaging/           the domain-to-module event mapping, audit writers, plus SpendingOutboxWiring.generated.cs and SpendingEventDecisions.generated.cs
    ReceiptPdfGateway/   the adapter with its wire types in Models/ and collaborators beside it
  WebApi/
    Expenses/
      SubmitExpense/     endpoint with its bindings in Requests/ and its response in Responses/
  Mcp/
    Expenses/
      SubmitExpense/     tool adapter beside its endpoint
Modules/{Product}.Spending.Contracts/
  Expenses/
    ExpenseId.generated.cs  Events/ExpenseReimbursedModuleEvent.generated.cs  ReadExpense/
  Module/ReadExpenseDirectory/
```

**Checked by:** `litespec check` reports `code-placement-drift` for a folder outside its closed set or naming no declared record, for a file directly at the Kernel or Platform root, for a file at a module project root other than the optional `{Module}Module.cs` partial hook file, its `{Module}Module.generated.cs` partial file and the project file, for a `Generated/` folder at a module project root, for a generated module-level file outside its explicit home, for a hand-written companion beside a sealed generated file, and for a `Models/` or concept subfolder under `Domain/Services/`, for a file in the wrong layer folder of its use case, for a reaction, job, or process orchestrator outside the folder of what it runs, for a `Processes/{Process}/` folder naming no declared process the module drives, for an `{Aggregates}/` folder naming no declared aggregate, for a use case folder naming no use case of that aggregate, for a file directly in an `{Aggregates}/` folder, for an aggregate folder directly in `Application/`, `WebApi/`, or `Mcp/`, for a singular `Domain/{Aggregate}/` folder, for a Domain type directly in `Domain/`, for an exception file outside `Exceptions/` and a domain event file outside `Events/`, for a subfolder under `Events/`, `Exceptions/`, `States/`, or `Identifiers/`, for a hand-written file under `Events/`, `Exceptions/`, `States/`, or `Identifiers/`, for a mixed flat and concept-subfolder layout in `Values/` that the record does not declare, for a `Values/` concept subfolder deeper than one level or not declared or past the grouping threshold, for a `Values/` file whose namespace does not end in `Values` flat or `Values.{Concept}` in its concept folder, for a domain event file not ending in `DomainEvent.generated.cs` or an exception file not ending in `DomainException.generated.cs`, for an `Events/Models/` subfolder, for a type under `Domain/{Aggregates}/` not starting with `{Root}`, for a state file outside `States/`, for a second store interface of one aggregate, for a `UseCases/` child folder naming no declared use case of that aggregate in exact PascalCase, for a `UseCases/{UseCase}/` folder holding more than one distinct use-case mark or a mark naming another use case, for a `{Root}.*.cs` partial file directly in `Domain/{Aggregates}/` once `UseCases/` exists, for a file directly in `Domain/{Aggregates}/UseCases/`, for an `Inputs/`, `Outputs/`, `Requests/`, `Responses/`, `Parsers/`, or `Models/` folder outside its allowed use-case folder, for a `Definitions/` folder outside an allowed `Application/` use-case folder, for a part or definition file holding more than one top-level type, for a tool adapter outside `Mcp/{Aggregates}/{UseCase}/`, `Mcp/Module/{UseCase}/`, or shared plumbing outside `Platform/Mcp/`, for tool code in `WebApi/`, for a file directly in `Ports/`, for a port interface not named `I{Port}.generated.cs` or with a role outside the closed suffix table, for a port folder with no adapter folder in `Infrastructure/`, for an adapter folder with no port folder, for an adapter class not ending in `Adapter`, for a `Parts/` folder anywhere, for a type beside the adapter class outside `Models/`, for a `Models/` type no adapter file names, for a port or adapter folder naming a declared module, for a repository implementation outside its aggregate's `Persistence/` folder, for a use-case model or adapter file in `Persistence/`, for a module-level use case outside `Module/`, for a non-actor file at a use-case root, for any other file directly in `Persistence/` outside the module store configuration, for a read-model document, key, reader, or projection outside `ReadModels/{Plural}/`, for a `Models/` folder under `ReadModels/`, for a read-model configuration outside `Persistence/ReadModelMappings/{Plural}/`, for an event handler in `Infrastructure/Persistence/`, for an interface or an assembly attribute in a Contracts code file, for a fact in a Contracts project outside its `{Aggregates}/Events/` folder, for an event file in an `Events/` folder that names no declared event or another fact, for a fact in an `Events/` folder outside the aggregate of the domain event it translates, for a command in a Contracts project outside the `{Aggregates}/{UseCase}/` folder of a public command, for a public use case message or result outside its `{Aggregates}/{UseCase}/` folder in the Contracts project, for a test folder naming no declared record, for a type whose namespace does not match its folder path through its layer segment including `Models`, `Definitions`, `Inputs`, `Outputs`, `Requests`, `Responses`, and `Values.{Concept}` suffixes, for a folder under `Rulebooks/` that is neither a model nor a set of a model the folder holds, for a file directly in the Rulebooks root, for loose files past 12 at a rulebook project root or inside its subject folders, and for a table in `Domain/Rulebooks/` read by more than its own module; `folder-ungrouped` for a folder past 12 files that holds none of its allowed groupings; and `mark-folder-drift` for a marked element outside the folder its mark names; `litespec check` reports `comment-only-file` and `dotnet build` reports `LS3011` at Error severity for a C# file in a claimed layer with zero type declarations, except `AssemblyInfo.cs`, `GlobalUsings.cs`, and assembly-attribute-only files.

### Name No Business Identifier in the Platform

**ID:** `litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The Platform MUST name no business identifier.

**Rationale:** The Platform carries the tenant and the actor across modules: the execution identity tenant and the principal subject. A business identifier in the Platform ties every module to a copy owned elsewhere, so each module converts at its own edge. The workspace module turns the tenant string into `WorkspaceId` and back, while the Platform tracks the tenant.

**Example:** The workspace module converts the tenant string into `WorkspaceId` at its edge and back when it answers; the Platform names only the tenant.

**Checked by:** `dotnet build` reports `LS2055` for a Platform file naming a module type or hard-coding a declared module name in a table, constraint, or map.

### Plug Modules into the Platform Through Contributions

**ID:** `litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module MUST plug into a platform capability by contributing data to the platform registry instead of copying platform code.

**Rationale:** Shared code built once stays consistent: the platform owns the serializer, the guard check, the converters, and endpoint discovery. Each module adds its stored types, closed-set discriminators, policies, and routes to those registries. A copy of platform code inside a module drifts at the next platform change, while an addition composes.

**Example:** The spending module adds its stored types and closed-set discriminators, and the platform builds the one serializer from every module addition.

**Checked by:** `dotnet build` reports `LS2024` for a module that holds store setup, a guard, or a converter the platform provides instead of contributing data through its module entry type.

### Keep Application Types in Their Layer Folders

**ID:** `litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An application MUST place each use case's messages, results, handlers, validators, parsers, mappings, and pipeline definitions in the use case's folder inside `Application/UseCases/`, its endpoint with request and response models in `Requests/` and `Responses/` inside `WebApi/`, its tool adapter with input and output models in `Inputs/` and `Outputs/` inside `Mcp/`, every port of the module in its own `Ports/{Port}/` folder holding the sealed generated interface `I{Port}.generated.cs`, where `{Port}` is `{Capability}{Role}` and `{Role}` is one of `Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, or `Provider`, with its signature types in `Models/` and no files directly in `Ports/`, each port's adapter in its `Infrastructure/{Port}/` folder with the same folder name, holding the adapter class named `{Tech}{Port}Adapter.cs` and ending in `Adapter` with its options class `{Adapter}Options.cs`, its wire types in `Models/`, and the collaborators it needs beside the adapter with no `Parts/` subfolder, and cross-module contracts grouped by aggregate in its Contracts project.

**Rationale:** One use case fills one folder per serving layer: its command, query, result, handler, validator, parser, and mapping in `Application/UseCases/{Aggregates}/{UseCase}/`, with message and result parts in `Inputs/` and `Outputs/` and pipeline definitions in `Definitions/`, with its endpoint in `WebApi/{Aggregates}/{UseCase}/` with transport models in `Requests/` and `Responses/`, and with its tool adapter in `Mcp/{Aggregates}/{UseCase}/` with tool models in `Inputs/` and `Outputs/`. A module-level read drops the aggregate segment in each. A shape shared by two use cases appears in each, as `litespec/core/backend-architecture#give-each-use-case-its-own-models` states.

Rules shared by two or more use cases of one aggregate live in `Domain/{Aggregates}/`. Module startup validators live in `Application/Startup/` and read Domain policies and module options; they hold no use-case behavior.

Each port of the module fills its own `Ports/{Port}/` folder, so `Ports/` shows the full list of what the module needs from outside: the sealed generated interface `I{Port}.generated.cs` with the types its signatures name in `Models/`, with no files directly in `Ports/`. Each adapter fills `Infrastructure/{Port}/` under the same folder name, with the adapter class named `{Tech}{Port}Adapter.cs`, its options class, its wire types in `Models/`, and its collaborators beside the adapter with no `Parts/` subfolder. Whether an interface counts as a port stays a reviewer judgment on the owning module. A module publishes data only through its Contracts project, grouped by aggregate, with no refusal and no interface in the published surface.

**Checked by:** `litespec check` reports `code-placement-drift` for a port folder holding no interface or more than one, for a port folder whose name is not its interface name without the `I`, for a type in a port folder outside `Models/` that the interface signatures do not name, for a type beside the adapter class outside `Models/` that is no collaborator file, and for a `Models/` type no adapter file names, and `dotnet build` reports `LS2018` for a `Ports/` file naming an `Application/`, `Infrastructure/`, `WebApi/`, or `Mcp/` type, a database context, or an Entity Framework Core type.

### Place Each Read Model in Its Top-Level Read Models Folder

**ID:** `litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each read model MUST live in a folder named for the read model in the plural inside the top-level `ReadModels/` folder of the module that declares it, holding the flat read-model document `<Name>ReadModel.cs`, the optional composite key `<Name>ReadModelKey.cs`, a `Projections/` subfolder holding one pure projection per source event named `<Name>On{Fact}Projection.cs` when the model follows a source event, and the optional reader interface `I<Name>ReadModelReader.cs` used only when store-specific SQL is required, each carrying the read model's mark, with no `Models/` subfolder and no custom writer class in the folder because the projection library owns transactional upserts, deletes, inbox dedup, and conflict retries.

**Rationale:** A read model gathers answers from module events and integration events and serves the reads of its module. Beside a use case it reads as a reaction, so it sits with the other read models instead: one folder per model shows every event that fills it and the one reader its use cases call. The mark on each class points to the record that names its sources. A projection that writes past its own read model is an unrecorded reaction, and a hand-written writer beside it duplicates the transactional behavior the projection library already owns.

**Example:**

```text
Modules/Claimwick.Reporting/ReadModels/ReimbursedExpenses/
  ReimbursedExpense.cs                              the flat read-model document, keyed by ExpenseId
  ReimbursedExpenseKey.cs                           the composite key, only when one typed id is not enough
  Projections/
    ReimbursedExpenseOnExpenseReimbursedProjection.cs one pure projection per source event
  IReimbursedExpenseReader.cs                       what Reporting use cases read, only when store-specific SQL is needed
```

A view no single domain module owns lives in a dedicated read-only module with `ReadModels/`, `Application/`, `Infrastructure/`, and `WebApi/` and no `Domain/`, subscribing only to published facts and referenced by no other module.

**Checked by:** `litespec check` reports `code-placement-drift` for a class carrying a read-model mark outside its read-model folder, and for a folder under `ReadModels/` that names no declared read model, `dotnet build` reports `LS2051` for a read-model type that performs input or output, and `dotnet build` reports `LS2054` for an Application event handler that writes a read-model set by hand.

### Keep Implementation Types Internal

**ID:** `litespec/packs/dotnet/architecture#keep-implementation-types-internal`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, validator, reaction, repository, endpoint

**Statement:** A handler, validator, definition, persistence implementation, or endpoint implementation MUST be declared `internal sealed`.

**Rationale:** A public type is visible to every assembly, so a public handler invites calls outside its design. Messages, results, and ports turn public only inside the Contracts project, while handlers, validators, and implementations stay `internal sealed`. Assembly scanning reads internal types through the module entry type, so scanning gives no reason to widen visibility. This provision binds [Backend Architecture](../../core/backend-architecture.md) for .NET.

**Checked by:** `dotnet build` reports `LS2001` for an implementation type that is not `internal sealed`.

### Expose Only Contracts and the Entry Point

**ID:** `litespec/packs/dotnet/architecture#expose-only-contracts-and-the-entry-point`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every type in a module project outside its module entry type MUST be internal.

**Rationale:** With one project per module, visibility forms the boundary: a public Contracts project and one public entry type, with all else internal. The compiler turns away direct use of another module internals, and the platform still discovers internal endpoints in each added module assembly.

**Checked by:** `dotnet build` reports `LS2028` for a public type in a module project outside its Contracts project and its generated entry type.

### Follow Layer Direction in Every File

**ID:** `litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A type MUST reference only the layers its own layer allows under the layer table of [Backend Architecture](../../core/backend-architecture.md).

**Rationale:** A layer is a role played by a folder: a file takes its layer from its top folder in the module. Global usings import namespaces for every file, so the rule covers them too. The project references plus the folder checks join the layer table into one boundary. This provision binds `litespec/core/backend-architecture#point-dependencies-inward` for .NET.

| From | May reference | Enforced by |
|---|---|---|
| Kernel | the base class library only | project references |
| Platform | Kernel and its libraries; never a module | project references |
| A module | Kernel, Platform, and other modules' Contracts projects | project references plus visibility: only the Contracts project and `{Module}Module` are `public`, everything else `internal` |
| A rulebook model | Kernel and its libraries | project references |
| A variant set | Its model and the Kernel | project references |
| `Domain/` | Kernel and the module's own `Domain/`, and the identifiers in other modules' Contracts projects | analyzer (folder) |
| `Ports/` | Kernel, the module's `Domain/` types, the identifiers in other modules' Contracts projects, Platform abstractions; never `Application/`, `Infrastructure/`, `WebApi/`, or `Mcp/`, and never a database context or Entity Framework type | analyzer (folder) |
| `Application/UseCases/{Aggregates}/{UseCase}/` | `Domain/`, its own use case folder including its `Inputs/`, `Outputs/`, and `Definitions/`, `Ports/`, top-level `ReadModels/` documents and reader interfaces, the identifiers in other modules' Contracts projects, the facts its reactions answer, another module's public queries and query results with a declared `queries` edge, Platform abstractions; never another use case folder, never `Infrastructure/`, `WebApi/`, or `Mcp/`, never another module's public command | analyzer (folder) |
| `Application/Startup/` | `Domain/`, `Application/Settings/`, Kernel values, and Platform abstractions; never a use-case folder, `Infrastructure/`, `WebApi/`, or `Mcp/` | analyzer (folder) |
| `ReadModels/{Plural}/` | Kernel, Contracts identifiers, its own module `Domain/` events and closed-set value types, and projection abstractions; never `Application/`, `Ports/`, `Infrastructure/`, `WebApi/`, or `Mcp/`, repositories, the read context, or mediators | analyzer (folder) |
| `Infrastructure/` | `Domain/`, `Ports/` (to implement them), `ReadModels/` (table mappings and optional readers), Platform, libraries | analyzer (folder) |
| `WebApi/{Aggregates}/{UseCase}/` | its own `Application/UseCases/{Aggregates}/{UseCase}/` (message and result) with its `Requests/` and `Responses/`, Kernel values, typed identifiers, Platform `Http/` and `Access/`; never `Ports/`, `Domain/` types, `Rulebooks/` types, repositories, `ReadModels/` types directly, `Infrastructure/`, `Mcp/`, another module's public query, public command or result, or another use case | analyzer (folder) |
| `Mcp/{Aggregates}/{UseCase}/` | its own `Application/UseCases/{Aggregates}/{UseCase}/` (message and result) with its `Inputs/` and `Outputs/`, Kernel values, typed identifiers, Platform `Mcp/` and `Access/`; never `Ports/`, `Domain/` types, `Rulebooks/` types, repositories, `ReadModels/` types directly, `Infrastructure/`, `WebApi/`, another module's public query, public command or result, or another use case | analyzer (folder) |
| Hosts | Platform, each module's entry type, and the variant sets it registers | project references |

**Example:** Domain names Kernel types, its own `Domain` types, and identifiers from other Contracts projects. `Ports` adds the module `Domain` types it serves and Platform abstractions, with no `Application`, `Infrastructure`, `WebApi/`, or `Mcp/` types.

Application names `Domain`, its own use case folder with its `Inputs/`, `Outputs/`, and `Definitions/`, `Ports`, top-level `ReadModels/` documents and reader interfaces, identifiers from other Contracts, facts its reactions answer, and public queries with a declared `queries` edge. A startup validator names `Domain`, module `Settings`, Kernel values, and Platform abstractions. A read model names Kernel values, Contracts identifiers, its own module `Domain/` events and closed-set value types, and projection abstractions. Infrastructure names `Domain`, the `Ports` it implements, `ReadModels/` table mappings and optional readers, Platform, and libraries. WebApi names its own Application message and result with its `Requests/` and `Responses/`, Kernel values, typed identifiers, and Platform `Http` and `Access`. Mcp names its own Application message and result with its `Inputs/` and `Outputs/`, Kernel values, typed identifiers, and Platform `Mcp` and `Access`.

Handlers, reactions, and jobs name another module's public query or query result with a declared `queries` edge, and reactions and jobs name public commands with a declared `commands` edge. An adapter in `Infrastructure/{Port}/` names Kernel values, typed identifiers, and the types of the port interfaces it implements, with no WebApi type and no Mcp type. A variant set points at its model and the Kernel, and a module points at the rulebook model it reads.

**Checked by:** `dotnet build` reports `LS1001` for a Domain type naming an outer-layer type, `LS2018` for an Application, Ports, ReadModels, WebApi, or Mcp type naming a type outside its layer, `LS2025` for an adapter in `Infrastructure/{Port}/` naming a Domain type outside those or a WebApi or Mcp type, and `LS2029` for another module's public query or query result named outside a handler, reaction, or job, and for another module's public command or command result named outside a reaction or job.

### Keep Use Case Folders Isolated

**ID:** `litespec/packs/dotnet/architecture#keep-use-case-folders-isolated`

**Strength:** required

**Applies to:** artifact: use-case, command-handler, query-handler, validator, endpoint, reaction

**Statement:** The folders of one use case MUST reference no type in the folders of another use case, except that a reaction in `Application/Reactions/` or a job in `Application/Jobs/` MAY name the command or query message of the use case it runs, the rows in that use case's `Inputs/` folder the message carries, and the command it sends for the use case its record names in `onRefusal`.

**Rationale:** The folders of one use case hold one behavior, so a link between two use case folders joins behaviors that change for different reasons. A reaction or job runs a use case through its message, and a message with input rows cannot be sent without building them, so the message and its inputs are the contract a trigger names; the handler, validator and outputs of that use case stay private to it. No handler sends a command: another module's public query is the one message a handler sends, with a declared `queries` edge.

A shape shared by two use cases appears in each, as `litespec/core/backend-architecture#give-each-use-case-its-own-models` states. Behavior shared more widely lives in the module or product folder that holds every consumer, as `litespec/core/backend-architecture#place-a-type-at-the-lowest-folder-that-holds-its-consumers` states. The rule covers files and global usings alike.

Kernel values stay referenced directly: money, typed identifiers, dates, and closed sets the Kernel owns come from any layer the layer table allows, and WebApi models carry them on the wire. The shared `Application` folders `Reactions`, `Jobs`, `Settings`, and `Startup` belong to no single use case: a use case folder names those types freely, and the check reports no link either way. The top-level `ReadModels/` folders belong to no use case either: an Application use case folder reads their documents through the read context or their optional reader interfaces, and the check reports no link either way.

**Checked by:** `dotnet build` reports `LS2019` for a use case folder naming a type in another use case folder.

### Reach Another Module Only Through Contracts

**ID:** `litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module MUST reach another module only through types its Contracts project publishes.

**Rationale:** The Contracts project is the public surface of a module, grouped by aggregate with identifiers, shared concept types, one `Events/` folder per aggregate holding its sealed generated module events, and one folder per public query or command. Each layer names only what it needs from another Contracts: identifiers across `Domain`, `Ports`, `Application`, and `WebApi`; facts in `Application` reactions; public queries and results in handlers, reactions, and jobs with a declared `queries` edge; public commands and results in reactions and jobs with a declared `commands` edge.

With one project per module, project references plus visibility form the boundary: only the Contracts project and the entry type are public, so other internals stay out of reach. A module publishes no refusal and no interface: it answers upstream facts through public commands from its reactions and jobs, asks public queries for current values, and reshapes kept data through its own read models.

**Checked by:** `dotnet build` reports `LS2020` for a module reference naming another module type outside its Contracts.

### Publish Only Data from Each Contracts Project

**ID:** `litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each Contracts project MUST publish only data grouped by aggregate, with no interface anywhere in the project.

**Rationale:** Data crosses the boundary; a call shape couples every consumer to provider code. The root holds one folder per aggregate with anything public, in the plural, and one folder per public module-level use case under `Module/`, with no files. Each `{Aggregates}/` folder in the Contracts project holds the identifier another module carries, the types shared across facts or messages of that aggregate, one `Events/` folder for the facts another module consumes, and one folder per public query or command with its message and result at the provider `Application` path.

Each fact sits as a sealed generated `<Root><Fact>ModuleEvent.generated.cs` file in the `Events/` folder of the aggregate of the domain event it translates, flat and generated-only with zero subfolders and zero hand-written files, with each complex payload part as its own standalone top-level `sealed class` file beside the event file and zero nested types in any event or payload file, beside the public query and command folders of that aggregate, with the namespace `{Product}.{Module}.Contracts.{Aggregates}.Events`. A module-level public use case sits in its own folder under `Module/` with `Inputs/` and `Outputs/` matching `Application`. Names stay business names: `ReadBusinessQuery` with `BusinessResult`, with no transport shapes, routes, or HTTP verbs.

**Example:**

```text
Modules/Claimwick.Spending.Contracts/
  Expenses/
    ExpenseId.generated.cs
    Events/
      ExpenseReimbursedModuleEvent.generated.cs
    ReadExpense/
      ReadExpenseQuery.generated.cs
      ReadExpenseResult.generated.cs
    CloseExpenses/
      CloseExpensesCommand.generated.cs
      CloseExpensesResult.generated.cs
  Module/ReadExpenseDirectory/
    ReadExpenseDirectoryQuery.generated.cs
    ReadExpenseDirectoryResult.generated.cs
```

**Checked by:** `litespec check` reports `code-placement-drift` for an interface in a Contracts project, for a fact in a Contracts project outside its `{Aggregates}/Events/` folder, for an event file in an `Events/` folder that names no declared event or another fact, for a fact in an `Events/` folder outside the aggregate of the domain event it translates, for a command in a Contracts project outside the `{Aggregates}/{UseCase}/` folder of a public command, for a public use case message or result outside its `{Aggregates}/{UseCase}/` folder in the Contracts project, for a module event or integration event record with no `Events/` folder, and for a fact type naming no declared module or integration event.

### Keep Each Identifier with Its Owner

**ID:** `litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A business identifier MUST live in the project of the module that owns its aggregate, as a sealed generated `{Root}Id.generated.cs` file in `{Aggregates}/` of the sibling Contracts project when another module carries it and in `Domain/{Aggregates}/Identifiers/` otherwise, and no business identifier lives in the Kernel.

**Rationale:** An identifier points at its aggregate, so it lives where the aggregate lives: in the owner Contracts project when another module carries it, beside the `Events/` folder and the public queries and commands of that aggregate, and in `Domain/{Aggregates}/Identifiers/` when no other module carries it. A copy placed by convenience drifts into three copies across consumer, Kernel, and owner, and a Kernel copy hides a Contracts cycle instead of forcing the shared concept into its owning module. The marker generic code uses for converters lives in the Kernel.

**Example:** `ExpenseId` belongs to `aggregate/spending.expense`. The reporting module carries it, so it lives in `Claimwick.Spending.Contracts/Expenses/ExpenseId.generated.cs`. An identifier no other module carries stays in `Claimwick.Spending/Domain/Expenses/Identifiers/`.

**Checked by:** `litespec check` reports `code-placement-drift` for a business identifier outside `{Aggregates}/` of the owning module's Contracts project or outside `Domain/{Aggregates}/Identifiers/` of that module, and for a business identifier in the Kernel.

### Compile Each Rulebook as a Model Project with Its Set Projects

**ID:** `litespec/packs/dotnet/architecture#compile-each-rulebook-as-a-model-project-with-its-set-projects`

**Strength:** required

**Applies to:** artifact: rulebook-model, variant-set

**Statement:** Each rulebook MUST compile as one `<Product>.<Area>/` model project holding immutable row records, keys, roles, closed sets, concrete table readers, and one concrete `{Area}Catalog` per area, with one `<Product>.<Area>.<Variant>/` set project per variant holding static readonly data rows only under `src/Rulebooks/`, with slice folders by subject mirrored in each set, host composition through `services.Add<Area>(x => x.Add<Variant>())`, and module-private `Domain/Rulebooks/` data held as static readonly data with no interfaces and no dependency injection.

**Rationale:** One model project gives every module the same types and lookups for an area, and one set project per variant keeps each country or branch values apart without copying types into each set. Concrete row records with one catalog keep every read on compiled lookups instead of behind an interface with one implementation, so a new subject adds rows and a reader instead of a contract and a registration.

Slice folders by subject, mirrored in each set, put the same subject in the same folder in the model and in every set. The host registers the sets it runs at startup, so a new variant touches the host and adds a set project while each module keeps pointing at the model.

**Example:** Claimwick travel area compiles as:

```text
src/Rulebooks/Claimwick.Travel/                the model: row types, roles, keys, lookups, the registry, composition, validation
  PerDiem/  Mileage/                           one folder per subject
src/Rulebooks/Claimwick.Travel.Germany/        one set per variant
  PerDiem/  Mileage/                           the same subjects
src/Rulebooks/Claimwick.Travel.Netherlands/
```

Each host registers the sets it runs:

```csharp
services.AddTravel(x => x.Add<Germany>().Add<Netherlands>());
```

**Checked by:** `litespec check` reports `code-placement-drift` for a folder under `src/Rulebooks/` that is neither a `<Product>.<Area>/` model project nor a `<Product>.<Area>.<Variant>/` set project of a model the folder holds, and for a file directly in the Rulebooks root. Review each host `Program.cs` for the `Add<Area>` call registering the sets the host runs, and each set for slice folders mirroring its model.

### Reference Rulebook Models from Modules and Sets from Hosts

**ID:** `litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts`

**Strength:** required

**Applies to:** artifact: rulebook-model, variant-set, command-handler, query-handler, reaction, job

**Statement:** Project references MUST run from modules to rulebook models, from variant sets to their model and the Kernel only, and from hosts to the sets they register.

**Rationale:** A module that points at a set ties itself to one country or branch, so modules point at the model and leave each set to the hosts that register it. A set that points past its model and the Kernel pulls operational code into per-variant values. Host registration is composition, so hosts point at the sets they run.

**Example:** Claimwick spending points at `Claimwick.Travel`, with country projects left to the hosts. `Claimwick.Travel.Germany` points at `Claimwick.Travel` and `Claimwick.Kernel`. The API host points at both country sets to register them.

**Checked by:** `litespec check` reports `rulebook-reference-invalid` for a module project referencing a variant set project, for a variant set project referencing anything but its model and the Kernel, and for a rulebook model project referencing a module.

### Mirror Modules, Aggregates, and Use Cases in One Namespace Tree

**ID:** `litespec/packs/dotnet/architecture#mirror-modules-aggregates-and-use-cases-in-one-namespace-tree`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every type in the Kernel, Platform, and module projects MUST live in the namespace tree that starts with the product name and follows the folders below the project root.

**Rationale:** When the namespace matches the folder path, `Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense` states the product, module, layer, use cases, aggregate, and use case without a map. A reader moves from a Domain aggregate to its handler, its repository, and its endpoint by name alone, following folders under [Naming and Code Style](../../workspace/naming.md). Each project takes its own name as its root namespace, so every namespace still starts with the product name. The aggregate folder is plural, so the namespace never hides the aggregate type the way `...Application.Expense.SubmitExpense` hides `Expense`. This provision binds `litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case` for .NET.

**Example:** The Expense aggregate of Claimwick's Spending module fills one branch:

```text
Modules/Claimwick.Spending/Domain/Expenses/Expense.cs
Modules/Claimwick.Spending/Application/UseCases/Expenses/SubmitExpense/SubmitExpenseHandler.generated.cs
```

The handler in the tree above has namespace `Claimwick.Spending.Application.UseCases.Expenses.SubmitExpense`. A type in a `Models/` subfolder ends in `Models`, a type in a `Definitions/` subfolder ends in `Definitions`, a type in an `Inputs/` subfolder ends in `Inputs`, a type in an `Outputs/` subfolder ends in `Outputs`, a type in a `Requests/` subfolder ends in `Requests`, a type in a `Responses/` subfolder ends in `Responses`, a type flat in `Values/` ends in `Values` with no concept suffix, and a type in `Values/{Concept}/` ends in `Values.{Concept}`.

**Reviewed for:** Does every type in the Kernel, Platform, and module projects carry the namespace its folder path implies, with `Models`, `Definitions`, `Inputs`, `Outputs`, `Requests`, `Responses`, or `Values.{Concept}` suffixes where those subfolders hold the type and no concept suffix where `Values/` is flat? Compare the namespaces with the folders.

### Keep Host Endpoints in Hosts

**ID:** `litespec/packs/dotnet/architecture#keep-host-endpoints-in-hosts`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Each host endpoint without a handler MUST live in its host project.

**Rationale:** Protocol endpoints, static assets, and development-only tooling belong to no use case folder, so the host keeps them. Each still carries its mark, and the placement check accepts a host endpoint in the host.

**Reviewed for:** Does every host endpoint without a handler live in its host project and carry its mark? Check the host endpoints beside the use case folders.

### Keep Business Values in the Kernel

**ID:** `litespec/packs/dotnet/architecture#keep-business-values-in-the-kernel`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The Kernel project MUST hold only the business values and the refusal exceptions every module uses, with no reference outside the base class library, grouped into `Domain/`, `Values/`, and `Auditing/` with no files at its root.

**Rationale:** Only the values every module speaks live here: money, typed identifiers, dates, the aggregate root, the domain exception, the refusal exceptions of product rules, and closed sets every module uses. The Kernel takes no package reference and no project reference, so a type a domain model may use is separated from a type only a host touches by the project boundary itself. A technical capability in the Kernel would drag its libraries into every module. `Domain/` holds the aggregate base, the domain event marker, and the domain exceptions; `Values/` holds money and the typed id marker; `Auditing/` holds the audit vocabulary.

**Example:**

```text
{Product}.Kernel/
  Domain/      AggregateRoot.cs  IDomainEvent.cs  DomainException.cs
  Values/      Money.cs  TypedId.cs
  Auditing/    the audit vocabulary
```

**Reviewed for:** Does the Kernel project hold only shared business values and the refusal exceptions of product rules, with no package reference and no project reference? Look at the Kernel project file and its files.

### Keep Technical Capabilities in the Platform

**ID:** `litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The Platform project MUST hold only technical capabilities that name no module, referencing only the Kernel, its libraries, and the base class library.

**Rationale:** Persistence setup, messaging, authorization, HTTP conventions, rulebook loading, and module composition are built once and stay generic. A module plugs in by contributing data, never by copying platform code. A business word in the Platform names a module the Platform never knows, and a module reference fails the build because the Platform project references no module project. Inside a capability past 12 files, one folder per sub-area groups it further, with each rulebook file beside the facts it reads.

**Example:**

```text
{Product}.Platform/
  Persistence/    store setup, serializer, Money and typed id converters, discriminator registry
  Messaging/      mediators, outbox, in-process dispatch, recurring jobs
  Access/         sessions, authorization guards, composable policies
                  (Permission, RecentSignIn, Self, System)
  Http/           endpoint discovery, problem details, refusal mapping, JSON
  Rulebooks/   rulebook loader and dated lookups
  Modules/        IModule contract and AddModules(...)
```

**Reviewed for:** Does any Platform file name a module, its aggregates, or its use cases, or does the Platform project reference a module project? Look at the Platform sources and its project references.

### Register Each Module Through Its Entry Point

**ID:** `litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each module MUST expose one public generated entry type in `{Module}Module.generated.cs` at the module project root implementing `IModule`, declaring `partial void ConfigureCustomAdapters(...)`, and registering everything the module holds, with the optional `{Module}Module.cs` partial hook file that implements that hook as the only hand-written module file at the project root and no `Generated/` folder at the root.

**Rationale:** The entry type is the module's only public surface beside its Contracts project: it registers the module's adapters, contributes its stored types, discriminators, policies, and routes, and gives hosts and scanners the assembly reference. Generation writes the registration from the records, so a module root holds no second registration file and no generated wiring beside the entry type. Each host adds the modules that run in it through `AddModules`, so two hosts share wiring through the platform instead of through a folder beside the modules that reaches into module internals.

**Example:** The generated `SpendingModule` type in `SpendingModule.generated.cs` at the module root implements `IModule` and declares `ConfigureCustomAdapters`; the optional hand-written `SpendingModule.cs` at the module root implements that hook, and each host program calls `AddPlatform()` and then `AddModules(...)` with the modules that run in that host.

**Reviewed for:** Does every module expose its generated entry type at its root beside the optional `{Module}Module.cs` partial hook file, hold no `Generated/` folder at its root, and does every host add its modules through `AddModules`? Look at each module project root and each `Program.cs`.

### Place Each Process Orchestrator in Application Processes

**ID:** `litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A process orchestrator MUST be a sealed generated `<ProcessName>ProcessOrchestrator.generated.cs` file in `Application/Processes/<ProcessName>/`, with one folder per process record the module drives, sending only the participant's public commands the process steps name.

**Rationale:** One folder per process keeps the driver beside the use cases it runs while apart from them: the orchestrator sends participant's public commands through the mediator, each in its own transaction, and follows the participants' facts. A driver inside a use-case folder reads as the use case it sits beside, and a driver naming a command no step names runs work the record leaves undescribed.

**Example:**

```text
Modules/Claimwick.AccountClosure/
  Application/
    Processes/
      CloseCompanyData/
        CloseCompanyDataProcessOrchestrator.generated.cs
```

The Claimwick account-closure orchestrator lives in `Application/Processes/CloseCompanyData/` and sends the spending erase-company-data command and the reporting erase-company-data command, each in its own transaction.

**Checked by:** `litespec check` reports `process-step-invalid` for a process step whose `runs` is not a participant's public command, and `dotnet build` reports `LS2021` for a command mediator held outside an endpoint, an event handler, a job, or a process orchestrator in `Application/Processes/`.

### Separate the Kernel, the Platform, and the Modules

**ID:** `litespec/packs/dotnet/architecture#separate-the-kernel-the-platform-and-the-modules`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A solution MUST use a `{Product}.Kernel` project for the business values every module speaks, a `{Product}.Platform` project for the technical capabilities, one `{Product}.{Module}` project per module grouped under `Modules/`, one `{Product}.{Area}` rulebook model project per rulebook with one `{Product}.{Area}.{Variant}` set project per variant grouped under `Rulebooks/`, and WebApi and optional Worker hosts grouped under `Hosts/`, at every size, and no project groups several modules into one modules project.

**Rationale:** Each module project then holds one full business capability: domain, use cases, ports, adapters, and endpoints in the module layer folders. The compiler draws the lines: the Kernel points at the base class library, the Platform skips module projects, and each module exposes its Contracts project and its entry type. Each rulebook model exposes its lookups to reading modules, with sets pointed at only by registering hosts.

The names shorten earlier patterns to what each project holds; [Lineage](../../learn/lineage.md#kernel-platform-and-port) states the sources and the names set aside.

**Example:**

```text
apps/api/src/{Product}.Kernel/
apps/api/src/{Product}.Platform/
apps/api/src/Modules/{Product}.{Module}/              one project per module
apps/api/src/Modules/{Product}.{Module}.Contracts/    its sibling Contracts project
apps/api/src/Rulebooks/{Product}.{Area}/              one model project per rulebook
apps/api/src/Rulebooks/{Product}.{Area}.{Variant}/    one set project per variant
apps/api/src/Hosts/{Product}.WebApi/
apps/api/src/Hosts/{Product}.Worker/     only when background work needs its own process
```

**Reviewed for:** Does the solution hold only the Kernel, the Platform, one project per module, the rulebook models with their sets, and their hosts, with the reference direction the dependency rules state? Check the solution file and the project references.

### Keep Composition in Hosts

**ID:** `litespec/packs/dotnet/architecture#keep-composition-in-hosts`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each host MUST compose its process in `Program.cs` and host registration modules, registering transport services there and calling `AddPlatform` and `AddModules`.

**Rationale:** Domain and Application state abstractions for hosts to wire. A registration call inside either layer flips the dependency direction and drags Infrastructure into layers that stay clear of it. Each module registers its own types through its entry type, and `Program.cs` calls `AddPlatform()` and `AddModules(...)` in one visible order, so two hosts share wiring through the platform. This provision binds [Backend Architecture](../../core/backend-architecture.md) for .NET.

**Example:** The platform call, the modules call, and the endpoint map, in order:

```text
AddPlatform(...)     persistence, messaging, access, auditing, HTTP, rulebooks
AddModules(...)      one entry type per module that runs in this host
MapEndpoints(...)    the endpoints the platform discovered
```

`Program.cs` shows the call order. The platform owns endpoint discovery, Problem Details, refusal mapping, and JSON; the host owns transport security, authentication, authorization, and OpenAPI.

**Reviewed for:** Does every host compose its process in `Program.cs` and host registration modules through `AddPlatform` and `AddModules`? Check each `Program.cs`.

### Compile Module Contracts as Sibling Projects

**ID:** `litespec/packs/dotnet/architecture#compile-each-contracts-folder-as-its-own-project`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module MUST compile its contracts as a sibling `{Product}.{Module}.Contracts` project beside the module project under `Modules/` and reference the Contracts projects of the modules it reaches instead of their module projects, with the Contracts project referencing only the Kernel and the Contracts projects whose identifiers its public types name.

**Rationale:** Project references can't form a cycle, and neither can module dependencies. Contracts references, `queries` edges, `commands` edges, and reactions to facts form a directed acyclic graph, and a cycle means a concept is split across two modules. If module projects referenced each other, the first cross edge would fail the build.

A Contracts project depends on no module project, so any module can reference the Contracts of the modules below it, and module projects never reference each other. An identifier that two modules carry lives in the Contracts project of the module that owns its aggregate, under `litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner`; no business identifier moves to the Kernel.

A Contracts project holds no domain type. The publishing module maps a domain event to its fact itself, so no factory in the Contracts project names the domain event.

**Example:**

```text
Modules/Claimwick.Spending/
  Claimwick.Spending.csproj                 references Kernel, Platform, Claimwick.Spending.Contracts,
                                            Claimwick.Reporting.Contracts
  SpendingModule.cs (only when the module implements the custom adapter hook)
  SpendingModule.generated.cs  Domain/  Application/  Ports/  Infrastructure/  WebApi/
Modules/Claimwick.Spending.Contracts/
  Claimwick.Spending.Contracts.csproj       references Kernel and the Contracts projects its public types name
  Expenses/
    ExpenseId.generated.cs  Events/ExpenseReimbursedModuleEvent.generated.cs  ReadExpense/
```

The Contracts project sits beside the module project: a nested project would need the outer project to exclude its files item by item, would put its build output inside the module tree, and shows awkwardly in IDEs.

**Reviewed for:** Does any module project reference another module project, does any Contracts project reference a module project or name a domain type, and do the Contracts projects reference each other without a cycle? Check the project references of each module and Contracts project.

## Conventions

None.
