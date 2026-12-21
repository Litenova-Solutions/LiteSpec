# Backend Architecture

**Stack:** any
**Concern:** application

The backend is a modular monolith of four layers with driven ports beside them: Domain holds business rules, Application coordinates use cases, Infrastructure holds technical adapters, and WebApi holds HTTP transport. This page is for developers who place types, folders, and module relationships in a LiteSpec backend. A type in the wrong layer or module still compiles, so the rules below fix every address and the direction of every reference.

## Concepts

### The Four Layers

A layer is the role a type plays, regardless of which folder or project holds it. The four layers form one inward-pointing chain: each layer references layers closer to Domain, so business rules compile and test without adapters or hosting.

| Layer | Holds | References |
|:---|:---|:---|
| Domain | Aggregates, state records, value objects, domain events, domain exceptions, repository contracts | Domain |
| Application | Commands, queries, results, handlers, validators, parsers, mappings, pipeline positions | Domain, Application, Ports, ReadModels |
| Infrastructure | Repositories, adapters, mappings, module registration | Domain, Application, Infrastructure, Ports, ReadModels |
| ReadModels | Flat read-model documents, composite keys, reader interfaces, pure projections | Domain events and closed-set value types of its own module, Kernel, Contracts |
| WebApi | Endpoints, request and response models, transport mappings | Application, WebApi, and from Domain: typed identifiers and Kernel values |

Each module also holds a `Ports/` folder beside the four layer folders with its driven ports, and an `Mcp/` folder beside `WebApi/` with its tool adapters. A module that declares a read model holds a `ReadModels/` folder beside `Ports/` with one folder per read model, and a module with none holds no such folder. Application and Infrastructure reference `Ports/` and `ReadModels/`, while Domain, WebApi, and Mcp stay clear of both. The layers deploy together as one modular monolith.

| Code in | Stays clear of |
|:---|:---|
| Domain | Application, Infrastructure, WebApi, Mcp, or ReadModels/ types; persistence, web, mediator, logging and dependency injection concerns |
| Application | Infrastructure, WebApi, or Mcp types; host transport types |
| `Ports/` | Application, Infrastructure, WebApi, Mcp, or ReadModels/ types |
| `ReadModels/` | Application, Ports, Infrastructure, WebApi, or Mcp types; repositories, the read context, or mediators |
| WebApi | Domain types other than typed identifiers and Kernel values; repositories; ReadModels/ types |
| Mcp | Domain types other than typed identifiers and Kernel values; repositories; ReadModels/ types; tool code in WebApi |
| A use case folder | Any type in another use case folder |
| A module | Another module's types outside its Contracts project, and any module outside its `dependsOn`; a variant set project |
| A rulebook model | A module project, and a variant set project |
| A variant set | A module project, and any project other than its model and the Kernel |

### The Rulebook Layer

A rulebook is a backend concept beside the module layer. It holds the rules that govern how operational records behave: rates, limits, deadlines, and templates that vary by a dimension such as a country or a branch. An area has one rulebook model, which owns the types and the lookups, and one variant set per variant, which owns the values alone. An area that varies by nothing keeps its one table in the model.

Rulebooks code lives in `src/Rulebooks/` beside `src/Modules/`: one project per model named `<Product>.<Area>`, and one per set named `<Product>.<Area>.<Variant>`. Slice folders inside both stay by subject. The dependencies point from the Kernel to a rulebook model to the modules. A variant set references its model and the Kernel. Hosts reference sets to register them, while modules reach rulebooks through the model.

### The Module Tree

Every module organizes its code as the module tree: one `Domain/` folder holding one folder per declared aggregate in the plural, one `Ports/` folder holding one folder per driven port of the module, one `ReadModels/` folder holding one folder per declared read model of the module, the `Application/`, `WebApi/`, and `Mcp/` layer folders holding one plural aggregate folder with one folder per use case inside it plus one folder per module-level use case, and one `Infrastructure/` folder holding `Persistence/` nested by aggregate and by read model, `Messaging/`, `Pipeline/`, and one adapter folder per port.

No `Generated/` folder sits at a module root: the generated entry partial sits at the root beside the hook file, module wiring sits in `Application/Startup/`, telemetry wiring in `Application/Telemetry/`, permissions in `Application/Security/`, refusal codes in `Application/Refusals/`, refusal fields in `WebApi/Refusals/`, outbox wiring and event decisions in `Infrastructure/Messaging/`, the persistence registry and store JSON configuration in `Infrastructure/Persistence/`, transitions in `Domain/{Aggregates}/States/`, and closed sets in `Domain/Values/` or `Domain/Rulebooks/`.

Only the optional `{Module}Module.cs` partial hook file, implementing `partial void ConfigureCustomAdapters(...)`, its `{Module}Module.generated.cs` partial file, and the `{Product}.{Module}.csproj` project file sit at the module root beside `Domain/`, `Application/`, `ReadModels/`, `Ports/`, `Infrastructure/`, `WebApi/`, and `Mcp/`. The sibling `{Product}.{Module}.Contracts` project holds the public surface grouped by aggregate, and other modules reference nothing outside it.

A command writing one aggregate sits in the aggregate folder its record names, and a command writing two or more aggregates sits under the `Module/` segment of each layer folder with its module-level record: the record tree groups the rest by aggregate, and the code mirrors the records.

A module publishes its public surface in its sibling Contracts project, grouped by aggregate. Each `{Aggregates}/` folder in that project holds the identifier another module carries, the types facts or messages of more than one aggregate carry with the aggregate owning the concept, one `Events/` folder holding one sealed generated module event file per fact another module consumes, and one folder per public query or public command of that aggregate. Other modules reference nothing outside it. A consumer reaction keeps its `On{Fact}/` folder under `Application/Reactions/`; no `On{Fact}/` folder sits in the Contracts project.

The Claimwick spending module shows the tree:

```text
Spending/
  SpendingModule.cs        optional hand-written partial hook file
  SpendingModule.generated.cs generated entry partial file at the module root
  Contracts/
    Expenses/              ExpenseId, Events/ExpenseReimbursedModuleEvent.generated.cs, ReadExpense/
    ReadExpenseDirectory/  a public module-level query
  Domain/
    Expenses/              Expense.cs, Expense.generated.cs, IExpenseRepository.cs, Identifiers/ExpenseId.generated.cs, States/, Entities/, Values/, Policies/, Events/, Exceptions/, UseCases/
    Expenses/UseCases/SubmitExpense/  Expense.SubmitExpense with the inputs only it reads
  Application/
    UseCases/
      Expenses/
        SubmitExpense/       command, result, handler, validator, and the reactions and jobs that run it, with Inputs/, Outputs/, and Definitions/
        ErasePersonalData/   the erase command, its handler, and the job that runs it
      Module/
        ReadExpenseDirectory/  a module-level query under the Module segment
    Reactions/
      OnExpenseSubmitted/  the reaction that sends the approval reminder
    Jobs/
      EraseExpiredPersonalData/  the job that runs the erase command once per expense
  ReadModels/
    ReimbursedExpenses/    a read model of another module's published facts
  Ports/
    ReceiptPdfGateway/     IReceiptPdfGateway.generated.cs with its signature types in Models/
  Infrastructure/
    Persistence/
      Expenses/            the expense repository with its stored documents and mapping
      ReadModelMappings/
        ReimbursedExpenses/  the read-model table mapping and SQL indexes
    Messaging/             the domain-to-module event mapping, audit writers
    Pipeline/              middleware, authorization conditions, authentication handlers
    ReceiptPdfGateway/     the adapter with its wire types in Models/ and its collaborators beside it
  WebApi/
    Expenses/
      SubmitExpense/       endpoint with request and response in Requests/ and Responses/
  Mcp/
    Expenses/
      SubmitExpense/       tool adapter beside its endpoint
```

The tree fixes every type's address: a reader moves from a Domain aggregate to its handler, its domain repository, and its endpoint without a map. Every level defines a closed set of folder names, and the check reports a folder outside the allowed set. Every folder name is a product noun (a module, an aggregate, or a read model), a business act (a use case), one of the four layers, a driven boundary (`Ports`), a read-model layer (`ReadModels/`), a record kind the product speaks (`Reactions`, `Jobs`), or a grouping from the closed set its place allows.

| Level | Allowed folders |
|:---|:---|
| Product root | `Domain/`, `Application/`, `Infrastructure/`, `WebApi/`, one per declared module |
| `Hosts/{Host}/` | declared capability subfolders only, such as `Development/`, `Startup/`, `Middleware/`, `Endpoints/`, `Auth/`, `Mcp/`, and `Http/`, with files only inside each subfolder and no deeper nesting |
| Module | `Domain/`, `Application/`, `ReadModels/`, `Ports/`, `Infrastructure/`, `WebApi/`, `Mcp/`; only the optional `{Module}Module.cs` partial hook file, implementing `partial void ConfigureCustomAdapters(...)`, its `{Module}Module.generated.cs` partial file, and the `{Product}.{Module}.csproj` project file sit at the module root beside those folders; no `Generated/` folder |
| Module `Application/Telemetry/` | the sealed generated `TelemetryWiring.generated.cs` file only; files only |
| Module `Application/Security/` | the sealed generated `Permissions.generated.cs` file only; files only |
| Module `Application/Refusals/` | the sealed generated `RefusalCodes.generated.cs` file only; files only |
| Module `WebApi/Refusals/` | the sealed generated `{Module}RefusalFields.generated.cs` file; files only |
| Contracts project root | one folder per aggregate with anything public, in the plural, and one folder per public module-level query; no files |
| Contracts project `{Aggregates}/` | the aggregate identifier when another module carries it, the types facts or messages of more than one aggregate carry when the aggregate owns the concept, one `Events/` folder for facts about the aggregate another module consumes, and one folder per public query or public command of that aggregate; no other files |
| Contracts project `{Aggregates}/Events/` | one sealed generated `<Root><Fact>ModuleEvent.generated.cs` file per consumed fact, flat with each complex payload type as a separate standalone `sealed class` file in the same folder carrying the `#payload` facet and zero nested types; no `On{Fact}/` folder, no `Models/` subfolder, and no other files or folders |
| Contracts project `{Aggregates}/{UseCase}/` and each public module-level query folder | the message, its result, the result parts, and an optional `Models/` subfolder; no other files or folders |
| Module `Domain/` | one folder per declared aggregate, in the plural, `Rulebooks/` when the module holds tables only it reads, and `Services/` when it holds a domain service whose calculation spans its aggregates; no files |
| Module `Domain/Rulebooks/` | the dated static rule data only this module reads, with no interfaces and no dependency injection; files only |
| Module `Domain/Services/` | the rare stateless domain services whose calculation spans aggregates of the module with no owning aggregate, flat as `{Concept}DomainService.cs` files only; no concept subfolders and no `Models/` subfolder |
| Module `Domain/{Aggregates}/` | the hand-written root file `{Root}.cs` implementing the generated `partial void {Act}Body(...)` hooks, the generated root file declaring those hooks, the repository interface as the aggregate's only store interface, `States/`, `Entities/`, `Values/`, `Policies/`, `Events/`, `Exceptions/`, `Identifiers/`, and `UseCases/`; no other files or folders. An aggregate of 10 or fewer files may omit `UseCases/` and any empty grouping folder |
| Module `Domain/{Aggregates}/States/` | the abstract state record with one sealed record per state and standalone state payload helpers as separate `sealed class` files with serialization attributes on their properties, plus the sealed generated `{Root}Transitions.generated.cs` file, flat and generated-only; zero subfolders and zero handwritten files |
| Module `Domain/{Aggregates}/Entities/` | the child entities of the aggregate; files only; omit when the aggregate has none |
| Module `Domain/{Aggregates}/Values/` | the immutable value objects and closed-set hierarchies, including sealed generated `{Set}ClosedSet.generated.cs` files in `Domain/Values/` or `Domain/Rulebooks/`; either flat under the `Values` namespace or one level of PascalCase concept subfolders under the matching `Values.{Concept}` namespace, never mixed flat and grouped in one aggregate |
| Module `Domain/{Aggregates}/Policies/` | pure single-aggregate domain rule types named `{Root}{Concept}Policy.cs`; files only |
| Module `Domain/{Aggregates}/Events/` | the sealed generated immutable domain event `sealed class` types named `{Root}{Fact}DomainEvent.generated.cs`, flat with each complex payload type as a separate standalone `sealed class` file in the same folder carrying the `#payload` facet and zero nested types; no `Models/` subfolder and no other files or folders |
| Module `Domain/{Aggregates}/Exceptions/` | one sealed generated exception per refusal rule, flat and generated-only; zero subfolders and zero handwritten files |
| Module `Domain/{Aggregates}/Identifiers/` | the sealed generated typed identifiers as `public readonly record struct` types, flat and generated-only; zero subfolders and zero handwritten files |
| Module `Domain/{Aggregates}/UseCases/` | one folder per use case declared under that aggregate, in the exact PascalCase name of the use case; no files |
| Module `Domain/{Aggregates}/UseCases/{UseCase}/` | the partial root file and the input records only that use case reads; files only |
| Module `Application/` | `UseCases/`, `Reactions/`, `Jobs/`, `Processes/`, `Notifications/`, `Settings/`, `Startup/`, `Telemetry/`, `Security/`, `Refusals/`, each omitted when empty; no `Contexts/` folder and no other files or folders |
| Module `Application/UseCases/` | one folder per use case declared under an aggregate the module owns, and one folder per module-level use case; no files |
| Module `WebApi/{Aggregates}/`, `WebApi/Module/`, `Mcp/{Aggregates}/`, `Mcp/Module/` | one folder per use case declared under that aggregate, and one folder per module-level use case under `Module/`; no files |
| Module `Application/Settings/` | the module options class; no other files |
| Module `Ports/` | one folder per driven port of the module; no files |
| Module `Ports/{Port}/` | the sealed generated interface `I{Port}.generated.cs`, where `{Port}` is `{Capability}{Role}` and `{Role}` is one of `Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, or `Provider`, plus `Models/`; a `*Port` suffix, a bare noun, and a plural suffix are forbidden |
| Module `Ports/{Port}/Models/` | every sealed generated signature type the interface names, directly or through another type in this folder, each named `*.generated.cs`; no flat signature type beside the interface |
| Module `Infrastructure/` | `Persistence/`, `Messaging/`, `Pipeline/`, one folder per port the module implements |
| Module `Infrastructure/Messaging/` | the module's message pipeline pieces: the domain-to-module event mapping, audit writers, and the resolvers and mappers the module registers into the message pipeline, plus `{Module}OutboxWiring.generated.cs` and `EventDecisions.generated.cs`; files only |
| Module `Infrastructure/Pipeline/` | the module's HTTP pipeline pieces serving no single use case: middleware, authorization conditions, authentication handlers; files only, past 12 files one folder per protocol holding that protocol's wire types beside its pieces |
| Module `Infrastructure/{Port}/` | the adapter class, its options class `{Adapter}Options.cs`, `Models/`, and collaborator files beside the adapter when the adapter needs them; several adapters of one port sit side by side |
| Module `Infrastructure/{Port}/Models/` | the external system's wire types: requests, responses, file records |
| Module `Infrastructure/Persistence/` | module-wide store setup, the sealed generated `{Module}PersistenceRegistry.generated.cs` file, and `{Module}StoreJsonConfiguration.generated.cs` when store JSON configuration is emitted, one folder per aggregate with a repository, and one `ReadModelMappings/` folder when the module declares read models; no other files |
| Module `Infrastructure/Persistence/{Aggregates}/` | the aggregate's repository implementation, stored documents, and mapping |
| Module `Infrastructure/Persistence/ReadModelMappings/{Plural}/` | the read-model table mapping, SQL indexes, and the optional reader implementation and backfill source; files only |
| Module `WebApi/` | the aggregate use case folders and the `Module/` use case folders of use cases reached over HTTP |
| Module `WebApi/{Aggregates}/{UseCase}/Requests/` | the request sub-types of that use case, one top-level type per file; concept subfolders past 10 files |
| Module `WebApi/{Aggregates}/{UseCase}/Responses/` | the response sub-types of that use case, one top-level type per file; concept subfolders past 10 files |
| Module `Mcp/` | the aggregate use case folders and the `Module/` use case folders of tools reached through MCP |
| Module `Mcp/{Aggregates}/{UseCase}/` | the tool adapter serving that use case; files only; no tool code in `WebApi/` |
| Module `Application/UseCases/{Aggregates}/{UseCase}/Inputs/` and `Application/UseCases/Module/{UseCase}/Inputs/` | the message and parsed-input sub-types of that use case, one top-level type per file; concept subfolders past 10 files |
| Module `Application/UseCases/{Aggregates}/{UseCase}/Outputs/` and `Application/UseCases/Module/{UseCase}/Outputs/` | the result sub-types of that use case, one top-level type per file; concept subfolders past 10 files |
| Module `Application/UseCases/{Aggregates}/{UseCase}/Definitions/` and `Application/UseCases/Module/{UseCase}/Definitions/` | the pipeline definition classes of that use case, including the hold definition when the record declares guards, one top-level type per file; files only |
| Contracts project `{Aggregates}/{UseCase}/Inputs/` and `Module/{UseCase}/Inputs/` | the public message input sub-types of that use case, one top-level type per file; no other files or folders |
| Contracts project `{Aggregates}/{UseCase}/Outputs/` and `Module/{UseCase}/Outputs/` | the public message and result sub-types of that use case, one top-level type per file; no other files or folders |
| Module `Application/Reactions/` | one `On{Fact}/` folder per fact the module answers; no files |
| Module `Application/Reactions/On{Fact}/` | the event-handler classes of the module answering that fact; no other files or folders |
| Module `Application/Jobs/` | one `{Job}/` folder per recurring scheduled job; no files |
| Module `Application/Jobs/{Job}/` | the job, schedule, and optional selection classes of that job; no other files or folders |
| Module `Application/Processes/` | one `{Process}/` folder per process record the module drives; no files |
| Module `Application/Processes/{Process}/` | the process orchestrator driving the process steps; files only |
| Module `ReadModels/` | one folder per declared read model of the module, in the plural; created only in modules that declare a read model; no files |
| Module `ReadModels/{Plural}/` | the flat read-model document, the optional composite key, the optional reader interface, and a `Projections/` subfolder holding one projection per source event when the model follows one, with no `Models/` subfolder; no other files or folders |
| Each use case folder holding its message, result, handler, validator, parser, mapping, and definitions, and each folder under `Reactions/`, `Jobs/`, `Processes/`, and `Settings/` | Files only, except `Inputs/`, `Outputs/`, `Requests/`, `Responses/`, and `Definitions/` subfolders where the rows above allow them, each created only when it holds a part |

A `Domain/{Aggregates}/` folder groups into `States/`, `Entities/`, `Values/`, `Policies/`, `Events/`, `Exceptions/`, `Identifiers/`, and `UseCases/` with one folder per use case. A `Domain/{Aggregates}/UseCases/` folder holds no files, a `Domain/{Aggregates}/Values/` folder stays flat or groups into one level of PascalCase concept subfolders with the namespace matching the folder and never mixes flat files with subfolders in one aggregate, and `Domain/{Aggregates}/Events/`, `Exceptions/`, `States/`, and `Identifiers/` folders stay flat and generated-only with zero subfolders and zero handwritten files and no `Models/` subfolder.

An `Application/` use-case folder groups its message sub-types into `Inputs/`, its result sub-types into `Outputs/`, and its pipeline definitions into `Definitions/`. A `Contracts/` use-case folder groups into `Inputs/` and `Outputs/`, and a `WebApi/` use-case folder groups into `Requests/` and `Responses/`. A `Ports/{Port}/` folder groups its signature types into `Models/`, an `Infrastructure/{Port}/` folder groups its wire types into `Models/` and keeps the collaborators its adapter calls beside the adapter, and an `Infrastructure/Pipeline/` folder past 12 files groups into one folder per protocol. Each grouping folder exists only when it holds a part. No folder groups by caller, and no folder carries the name `Commands`, `Queries`, or `Handlers`.

Every generated data carrier is a standalone `sealed class` file with an explicit constructor assigning every property, documented `{ get; init; }` properties, XML documentation from the authored field meanings, zero nested types, and a trace mark, with no primary constructor on a class. Only typed identifiers, read-model composite keys, and aggregate state base and cases stay records. EF Core read-model documents keep private setters with `ApplyUpdate`, while Marten documents use the explicit constructor with `{ get; init; }` properties.

A file takes its layer from its top folder in the module. The role suffix states the file's role inside that layer: `Endpoint`, `Request`, and `Response` sit in `WebApi/{Aggregates}/{UseCase}/` with request sub-models in `Requests/` and response sub-models in `Responses/`, and `Command`, `Query`, `Result`, `Handler`, `Validator`, and the use case steps sit in `Application/UseCases/{Aggregates}/{UseCase}/` with message sub-types in `Inputs/`, result sub-types in `Outputs/`, and pipeline definitions in `Definitions/`. Port interfaces sit in `Ports/{Port}/`, with their adapters in `Infrastructure/{Port}/`, and tool adapters sit in `Mcp/{Aggregates}/{UseCase}/`. A module-level use case takes the `Module` segment in each layer: `Application/UseCases/Module/{UseCase}/`, `WebApi/Module/{UseCase}/`, `Mcp/Module/{UseCase}/`, and `Module/{UseCase}/` in the Contracts project.

Each trigger sits in its trigger folder. The event handler of a reaction sits in the `Application/Reactions/On{Fact}/` folder named for the fact it answers, and the class of a job sits in its `Application/Jobs/{Job}/` folder. The adapters they call live in the port adapter folders of `Infrastructure/`.

Inside a product layer folder, subfolders stay free (`Application/Pipeline/`, `Infrastructure/Development/`), because the folder states the layer and the lowest-folder rule already placed the type.

A module keeps one plural aggregate folder holding one folder per use case inside each layer that serves it; a module-level use case sits under the `Module/` segment in each layer that serves it.

Every module keeps its plural aggregate folder in every layer, whatever its number of aggregates and even with the aggregate's name equaling the module's: one shape everywhere lets a reader and a tool find code from a record without knowing how many aggregates a module holds today, and a second aggregate added later moves nothing. Models stay separate, and data flows one way: request model, command, aggregate, result, response model. The endpoint maps the request in and the result out, and the handler returns a result, not the aggregate.

A typed identifier another module carries lives in the aggregate folder of its owner's Contracts project, so the one rule covers identifiers too; an identifier no other module carries lives in the aggregate's `Domain/` folder. A module publishes no refusal and no interface. To trigger an act on an upstream module's aggregate, a reaction or job of the module sends that module's public command through the mediator; to read an upstream module's current value, a handler, reaction, or job of the module sends that module's public query through the mediator. A downstream change arrives as a fact the downstream module's reaction answers. Each module answers with its own refusals.

Kernel values stay in the product `Domain/`. Product-wide technical capabilities stay in the product `Application/`, `Infrastructure/`, and `WebApi/` folders: persistence setup, messaging, authorization, auditing, and HTTP conventions. The product `WebApi/` folder holds what endpoints of two or more modules compile against: the endpoint contract and the current actor.

Two rules place each type inside the tree. The lowest-folder rule places behavior such as a rule calculation or an adapter in the use case, module, or product layer folder; every port of a module lives in its `Ports/` folder instead, whether one use case or many call it. Across modules a type stays unshared, and the owning module publishes it in its Contracts project. A message, result, result part, transport model, or mapping belongs to one use case and sits in its folder. A type's private shapes stay private beside it instead of moving up the count.

The product layer folders hold what remains after the count; they are no destination anyone chooses. A folder named for no reason (`Shared`, `Common`, `Util`, `Helpers`, `Core`, `Misc`) accepts every type placed in it, until a tenth of the layer sits outside the module tree, unreviewed and belonging to no aggregate.

### Commands Change State and Queries Read It

CQRS separates the command and query models inside the one Application layer: commands change state, queries read it. A command changes one aggregate instance through its domain repository, while a query projects read results without loading an aggregate and without writing. The declared exception is a use case whose record declares `consistency: atomic` over several aggregates with a decision record naming the use case and the invariant that takes both in one transaction, and it names each aggregate it changes.

A reaction answers its trigger by running one command or sending a notification, and a scheduled or one-off job runs one command per item in its selection; neither travels the command pipeline itself. A handler sends no command and no event: an endpoint, an event handler, and a job send commands, while a handler, reaction, or job sends another module's public query with a declared `queries` edge. Submitting an expense runs a `SubmitExpense` command through the handler and the domain repository. Reading an expense runs a query that projects the stored data directly to its result.

A use case folder reads as the use case: its message, handler, validator, definitions, and result. Production of a file format, rendering, or parsing lives in Infrastructure behind a module port: the module declares the port in its `Ports/` folder and hands the gathered input to it. The export-expenses use case declares `IExpensesArchiveGateway` in `Ports/ExpensesArchiveGateway/` and hands it the gathered lines; the writer adapter lives in `Infrastructure/ExpensesArchiveGateway/`, split into one writer per archive section beside the adapter.

Business rules live with the data they guard. An aggregate or value object is the place that enforces a state transition or invariant, so a rule duplicated in a handler drifts from the aggregate that owns it. A deciding step lives once: the receipt threshold check lives on the expense aggregate. A coordinating step, such as mapping a request or loading two records in order, is copied into each use case that performs it, since a shared coordinator couples the use cases that call it. Where a reaction runs each follow-on act, the act raises its fact and the other use case answers it.

### Modules Talk Through Contracts

A module is downstream of the modules it depends on, and upstream of the modules depending on it. A depends on B with A referencing B's Contracts, sending B's public queries or public commands, or reacting to B's facts. Every relationship between two modules has one direction, so the dependency graph over all four edge kinds holds no cycle. A cycle means a concept is split across two modules, and the fix moves the concept into one of them. Two modules that each take the other's model merge into one module, or the shared concept moves into the module that owns it.

Commands and queries flow upstream, and facts flow downstream. A downstream module sends an upstream module's public queries and public commands and reacts to its facts. An upstream module sends no query, command, or reaction to a downstream module: with downstream work finished, the downstream module calls its public command. In the Claimwick product, the reporting module sits downstream of the spending module. Reporting sends spending's public read-expense query and spending's public commands through the mediator, and follows spending's published facts. Spending sends nothing to reporting and answers no reporting fact.

Across modules, each read takes one of three paths. A module that takes another module's current value asks the provider's public query from its handler, reaction, or job, with a declared `queries` edge. A module that reshapes another module's data and keeps it locally holds its own read model of it in its `ReadModels/` folder, built from the owner's published module events. A view no single module owns lives in a dedicated read-only module that subscribes only to published facts and that no other module references. A screen that shows another module's data calls the owner's own query. A module loads the other module's aggregate or repository in no case.

A command changes the aggregates of its own module. An act on an upstream module's aggregate runs as that module's public command, sent by the caller's reaction or job through the mediator: the owning module runs its own handler through its own pipeline and enforces its own invariants, with the caller declaring the send as `effects.commands` naming the owner's public command use case. An act on a downstream module's aggregate runs as a reaction to the fact the command raised. A reaction to another module's fact subscribes to the published module event, not to the domain event behind it. A fact from outside the product arrives as an inbound integration event.

A process spanning modules takes one driver: the most downstream participant, which already depends on every other participant, or a process module that depends on all of them. The driver runs the process through the participants' public commands and follows their facts, so each edge points upstream and the graph holds no cycle. Choreography, with each participant answering the others' facts, stays allowed where it creates no cycle. In the Claimwick product, a period close spanning spending and reporting runs from the reporting module, which sends spending's public commands for each spending step and follows spending's facts. Spending answers no reporting fact.

A text reference that crosses modules as text travels as one contract type with one parser and one formatter in the publishing module's Contracts project. In the Claimwick product, a payout reference travels from spending to reporting as text. Spending publishes the reference as a contract type with one parser and one formatter, and reporting builds and reads it through that type alone.

### Background Work Has a Named Host

Durable dispatch, queue consumption, and scheduled work run under a declared execution host: the WebApi process or a Worker project. The declaration lives in a Decision record, following the model rule on recording each technical choice as a decision. Durable dispatch and queue consumption follow the outbox extension, and scheduled work follows the jobs extension. The host is a composition decision, not a code-placement decision. A reaction class sits in its `Application/Reactions/On{Fact}/` folder, and a job class sits in its `Application/Jobs/{Job}/` folder. The outbox dispatcher and the scheduler that drive reactions and jobs live in Worker with that project present, otherwise in Infrastructure, and the host registers them.

Each host registers its own transport services and calls the shared composition entry points, so the full composition of a process is visible in one place. A second provider built mid-registration resolves a different object graph from the one the host runs. WebApi and Worker are the composition roots. Domain contains no registration code, and Application exposes contracts without resolving services. Registration lives in host entry points and host registration modules: Infrastructure registers providers and options, while WebApi registers transport, authentication, and documentation.

Background work that scales, deploys, or isolates on its own takes its own process. A restart to deploy an endpoint change interrupts a dispatch loop, and request load and dispatch load compete for one thread pool, so neither scales alone. An application whose outbox dispatches a few messages each minute runs it in WebApi. An application that dispatches continuously, or whose dispatch survives an endpoint deployment, creates the Worker project. A `Hosts/{Host}/` folder holds only its declared capability subfolders with files only inside each subfolder and no deeper nesting, so no host interior stays unchecked.

### Boundaries Stay Closed and Checked

Implementations stay inside their layer and closed to extension. A public handler allows direct construction that bypasses the pipeline, and an inheritable one splits behavior across subclasses. Messages, results, and ports turn public where another layer uses them, and automatic discovery gives no reason to widen visibility.

Layer references, package boundaries, visibility, module folders, and aggregate inheritance are invisible at runtime: the application runs the same with or without them. Without mechanical proof on every run, each one erodes unnoticed. The analyzers and `litespec check` already prove the boundaries a stack page names as checked, plus the rows in the table below. A check over method bodies reports an outer-layer call inside a method, which a test over compiled signatures misses. A comment-only `.cs` file with zero type declarations, outside assembly-attribute and global-using files, fails the build and the check.

An architecture test that repeats a covered boundary holds a second copy of a rule the build or the check already enforces, and the copy drifts while the analyzer or the check keeps reporting the breach. Architecture tests hold the rest: a boundary the checks cover in part, and a structural decision the project itself made that no LiteSpec tool names.

| Structural boundary | Covered by |
|:---|:---|
| A folder sits outside the closed set its level allows, or a module folder carries no declared module | `record-placement-invalid` from `litespec check` |
| A marked code element, test, or folder sits outside the folder its record names, or a folder carries no declared record | `mark-folder-drift` and `code-placement-drift` from `litespec check` |
| A folder or type carries a technical grouping name such as `Shared`, `Common`, or `Helpers` outside the declared Kernel | `name-reason-missing` from `litespec check --review` |

In the Claimwick product, no architecture test repeats the checks that report an outer-layer type in Domain, an enum in Domain, a command handler that holds a write session, or a handler that authorizes itself. The architecture suite keeps a test that no module reaches another module outside its `dependsOn`, with a type in the other module's Contracts project staying allowed.

## Standards

### Point Dependencies Inward

**ID:** `litespec/core/backend-architecture#point-dependencies-inward`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A reference MUST point inward, so Domain references no outer layer and WebApi composes the process.

**Rationale:** Inner code references no outer code, so business rules compile and test without adapters or hosting. An outward reference places technical concerns in Domain or coordination in Infrastructure. The reference matrix in [Dependencies](../workspace/dependencies.md) applies as written.

**Example:** Every reference points from an outer layer to an inner one: Application references Domain, Infrastructure references both, and Domain references neither.

![The four layers and their references: WebApi references Application and WebApi, and from Domain only typed identifiers and Kernel values; Infrastructure references Domain, Application, and Infrastructure; Application references Domain and Application; Domain references only Domain.](../assets/diagrams/backend-dependencies.svg)

**Reviewed for:** Is any outer layer referenced from an inner one? Look at the reference graph in the code.

### Own Each Layer's Contract Types

**ID:** `litespec/core/backend-architecture#own-each-layers-contract-types`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A layer MUST define its own outward contracts rather than reuse an inner layer's type or another module's contract type, except for Kernel values and aggregate typed identifiers.

**Rationale:** With each layer defining its own outward contracts, a change to an inner shape stops at the boundary instead of forcing changes in every outer layer. Kernel values cross layer boundaries because the Kernel is shared by definition, and aggregate typed identifiers cross them because messages identify their targets. A provider's public query or public command answer stays inside the consumer's Application code, and a use case returns it in no result or transport model of its own. Domain takes plain values and identifiers, not a provider's result.

**Reviewed for:** Is any inner layer's type reused as an outward contract, or any other module's port answer returned as-is, outside Kernel values and aggregate typed identifiers? Look at the results and transport models in each layer's folders.

### Produce File Formats in Infrastructure

**ID:** `litespec/core/backend-architecture#produce-file-formats-in-infrastructure`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, job

**Statement:** Production of a file format, rendering, and parsing MUST live in Infrastructure behind a module port, even when the code uses only the base class library.

**Rationale:** An archive, CSV, PDF, or audit-file writer that uses the base class library alone passes each layer check while doing infrastructure work. A writer sitting in the use case folder fills it with code the use case calls, and the folder reads as anything but the use case. Behind a module port, the folder holds the message, handler, validator, definitions, and result.

**Example:** The export-expenses use case declares `IExpensesArchiveGateway` in `Ports/ExpensesArchiveGateway/` and hands it the gathered lines; the writer adapter lives in `Infrastructure/ExpensesArchiveGateway/`, split into one writer per archive section beside the adapter.

**Reviewed for:** Does any Application folder produce a file format, render, or parse, instead of calling an Infrastructure port? Look for archive, CSV, JSON-writer, PDF, and rendering libraries in the Application folders.

### Organize Code by Module, Aggregate and Use Case

**ID:** `litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every module MUST organize its code as the module tree with no `Generated/` folder at its root, a sibling `{Product}.{Module}.Contracts` project holding the public surface grouped by aggregate, one `Domain/` folder holding one folder per declared aggregate in the plural, one `Ports/` folder holding one folder per driven port of the module, one `ReadModels/` folder holding one folder per declared read model of the module, the `Application/`, `WebApi/`, and `Mcp/` layer folders holding one plural aggregate folder with one folder per use case inside it plus a `Module/` folder holding one folder per module-level use case, and one `Infrastructure/` folder holding `Persistence/` nested by aggregate and by read model, `Messaging/`, `Pipeline/`, and one adapter folder per port, using only the folder names its level allows.

**Rationale:** One plural folder per declared aggregate under `Domain/`, one folder per driven port under `Ports/` with its adapter in `Infrastructure/`, `Messaging/` with the module's message pipeline pieces, one folder per aggregate under `Persistence/`, `Pipeline/` with the module's HTTP pipeline pieces, and one plural aggregate folder with one folder per use case inside each layer that serves it fix every type's address: a reader moves from a Domain aggregate to its handler, its repository, its endpoint, and its tool adapter without a map. The closed folder names at each level keep that reading exact, because a folder outside the allowed set is reported and no second organization grows beside the tree.

A module publishes what other modules reference in its sibling Contracts project grouped by aggregate, every use case sits in the aggregate folder its record names or directly in the layer folders when its record sits at module level, and each reaction sits in `Application/Reactions/On{Fact}/` named for the fact it answers while each job sits in `Application/Jobs/{Job}/`. Every module keeps its plural aggregate folder in every layer, whatever its number of aggregates and even when the aggregate's name equals the module's.



A folder named for a technical grouping rather than a module defeats the rule: the next unrelated type fits it too. `Shared`, `Common`, `Util`, `Helpers`, `Core`, and `Misc` inside a layer are the names that do this.

**Example:**

```text
Spending/
  SpendingModule.cs           optional hand-written partial hook file
  SpendingModule.generated.cs generated entry partial file at the module root
  Contracts/
    Expenses/                 ExpenseId, Events/ExpenseReimbursedModuleEvent.generated.cs, ReadExpense/ (query and result)
    Policies/                 the identifier, one Events/ folder per aggregate holding its generated module events, and the public queries and public commands of the policy aggregate
  Domain/
    Expenses/                 Expense.cs, Expense.generated.cs, IExpenseRepository.cs, Identifiers/ExpenseId.generated.cs, and the state, entity, value, policy, event, exception, and use-case groupings
    Policies/                 the policy aggregate with its own groupings
  Application/
    UseCases/
      Expenses/
        SubmitExpense/
        ErasePersonalData/    the erase command, its handler, and the job that runs it
      Module/
        ReadExpenseDirectory/   a module-level query under the Module segment
    Reactions/
      OnApprovalReminder/     the reaction that only sends the approval reminder
    Jobs/
      EraseExpiredPersonalData/ the job that runs the erase command once per expense
  ReadModels/
    ReimbursedExpenses/       a read model of another module's published facts, in the plural
  Ports/
    ReceiptPdfGateway/        IReceiptPdfGateway.generated.cs with its signature types in Models/
  Infrastructure/
    Persistence/              module-wide store setup, with one folder per aggregate
      Expenses/               the expense repository with its stored documents and mapping
    Messaging/                the domain-to-module event mapping, audit writers
    Pipeline/                 middleware, authorization conditions, authentication handlers
    ReceiptPdfGateway/        the adapter implementing Ports/ReceiptPdfGateway/, same folder name, with its wire types in Models/ and its collaborators beside it
  WebApi/
    Expenses/
      SubmitExpense/
  Mcp/
    Expenses/
      SubmitExpense/       the tool adapter beside its endpoint
```

The placement check asserts these folder names directly.

```text
fail when a type path contains Shared, Common, Util, Helpers, Core, or Misc
```

**Reviewed for:** Is any module, aggregate, use case, notification, external-system, or read-model folder without a declared record, with a forbidden folder name, or with a technical-grouping name? Look at the folder paths in each module.

### Group a Folder That Holds Past Twelve Files

**ID:** `litespec/core/backend-architecture#group-a-folder-that-holds-past-twelve-files`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A folder that holds past 12 files MUST hold the grouping folders the closed set of its place allows.

**Rationale:** A folder past 12 files with no groupings reads as one long listing: a reader finds a file by search alone, and review misses what the folder holds. Each kind of place has a short closed list of grouping folders. A use case folder holds its files flat except for the allowed `Inputs/`, `Outputs/`, `Requests/`, `Responses/`, and `Definitions/` subfolders: it stays small with fan-out living in a reaction or a job.

**Example:** A `Domain/Expenses/` folder past 12 files groups each root action into its own `UseCases/{UseCase}/` folder, so `Domain/Expenses/UseCases/SubmitExpense/` mirrors `Application/UseCases/Expenses/SubmitExpense/`.

**Checked by:** `litespec check` reports `folder-ungrouped` for a folder past 12 files that holds none of its allowed groupings.

### Place a Type at the Lowest Folder That Holds Its Consumers

**ID:** `litespec/core/backend-architecture#place-a-type-at-the-lowest-folder-that-holds-its-consumers`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A type that is not a use case's own model MUST live at the lowest folder containing every consumer that names it.

**Rationale:** Counting consumers gives each type exactly one folder, so placing a type takes no judgment. The lowest folder is the use case folder with one referencing use case, the module folder with several use cases of one module referencing it, and the product layer folder with several modules referencing it and no module between them. A domain rule several use cases of one aggregate reference lives in that aggregate's `Domain/{Aggregates}/` folder. Every port of a module lives in the module `Ports/` folder instead, whether one use case or many call it, with its adapter in `Infrastructure/`, so the consumer count places no port.

A type another module references is published by its owning module in `Contracts/`; across modules a type stays unshared. A use case file's layer comes from its top folder in the module, and a type referenced from Infrastructure alone is an Infrastructure type. A type that exists to shape one contract's input or output stays with that contract, and a closed enumerated set stays whole. A use case's own models stay out of the count: a message, result, result part, transport model, or mapping belongs to one use case, so the count places behavior such as ports, rule calculations, and adapters.

The Kernel values are the one product `Domain/` folder a solution keeps. Its membership is closed by `litespec/core/backend-architecture#own-each-layers-contract-types`; it is no place for types that fit nowhere else. A service that coordinates several aggregates lives in the module that owns the aggregates it reads and writes, not with whichever module calls it first.

**Reviewed for:** Is any type sitting above the lowest folder holding every consumer that references it? Look at each type beside its consumers, watching for Shared, Common, Util, Helpers, Core, or Misc folders.

### Give Each Use Case Its Own Models

**ID:** `litespec/core/backend-architecture#give-each-use-case-its-own-models`

**Strength:** required

**Applies to:** artifact: use-case, endpoint

**Statement:** A message, result, result part, transport model or mapping MUST belong to exactly one use case and sit in its folder, so two use cases that need the same shape each declare their own.

**Rationale:** A shared shape couples two use cases that change for different reasons: one use case adds a field, and the other starts returning it. Counting consumers for shapes moves messages and results out of their use cases into module folders that hold more models than behavior. A copied shape costs a few lines and decides nothing, so it drifts into no wrong answer. A rule is different: two copies of a rule disagree, so a rule lives once in Domain where every use case reads it.

Kernel values are the exception: money, typed identifiers, dates, and closed sets the Kernel owns come referenced directly from any layer the layer table allows, and copying one into a use case folder breaks the rule.

**Example:** The submit-expense and approve-expense use cases each return the expense they acted on. Each declares its own result with the fields its caller needs, and neither result lives in `Domain/Expenses/`.

**Checked by:** `dotnet build` reports `LS2019` for a use case folder referencing a type in another use case folder, and `litespec check` reports `code-placement-drift` for a message, result or transport-model file outside a use-case folder.

### Read Another Module Only Through Its Contracts

**ID:** `litespec/core/backend-architecture#read-another-module-only-through-its-contracts`

**Strength:** required

**Applies to:** artifact: command-handler, port, query-handler; when: cross-module

**Statement:** A module needing another module's data MUST read it through the provider's public query sent with a declared `queries` edge, through its own read model built from the owner's module events, or, on a screen, through the owner's own query.

**Rationale:** A module that loads another module's aggregate or repository couples its reads to the owner's consistency boundary and storage. A general reader in the owner's `Contracts/` grows a method per caller, with no record saying which fields cross. The three allowed paths each state what crosses. The provider's public query answers with the owner's current value, sent with a declared `queries` edge, under `litespec/core/backend-application#send-cross-module-queries-and-commands-through-the-mediator`. A read model states each field it copies from a published event, under `litespec/core/backend-application#read-another-modules-state-through-a-read-model`. A screen joins each owner's query, under `litespec/core/ui-ia#compose-each-screen-from-its-owners-queries`.

**Example:** In the Claimwick product, the reporting module reads the current expense through spending's public read-expense query, sent with a declared `queries` edge. It keeps its own `read-model/reporting.reimbursed-expense`, filled from the spending module's expense-reimbursed module event, for the reshaped rows its lists show. It loads no spending aggregate, no spending repository, and no spending reader.

**Reviewed for:** Does any cross-module read load another module's aggregate or repository, or call a general reader instead of a public query sent with a declared edge, a read model, or a screen joining owner queries? Look at the cross-module reads beside the declared edges.

### Give Every Module Relationship One Direction

**ID:** `litespec/core/backend-architecture#give-every-module-relationship-one-direction`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every relationship between two modules MUST have one direction, so the module dependency graph over Contracts references, `queries` edges, `commands` edges, and reactions to facts holds no cycle.

**Rationale:** A relationship with two directions says each module builds on the other, so neither has a seam to split along. One direction per relationship keeps the graph acyclic: A depends on B with A referencing B's Contracts, sending B's public queries or public commands, or reacting to B's facts, and no chain of such edges returns to its start. A cycle means a concept is split across two modules, and the fix moves the concept into one module, under `litespec/core/backend-architecture#merge-modules-that-need-each-others-model`.

**Example:** In the Claimwick product, reporting depends on spending through its declared edges to spending's public queries, and spending depends on nothing. A spending edge back to reporting closes a cycle and is reported naming both modules and the edges.

**Checked by:** `litespec check` reports `module-dependency-invalid` for a cycle in the module dependency graph over Contracts references, `queries` edges, `commands` edges, and reactions to facts.

### Send Commands and Queries Upstream

**ID:** `litespec/core/backend-architecture#send-commands-and-queries-upstream`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, reaction, job; when: cross-module

**Statement:** A module MUST send another module's public queries and public commands only upstream, follow only upstream facts, and direct no query, command, or reaction at a downstream module.

**Rationale:** The direction rule works in practice through this provision. A downstream module sends an upstream module's public queries and public commands and reacts to its facts. An upstream module queries, commands, or reacts to a downstream module in no case: choreography across the boundary makes two modules depend on each other, which the direction rule forbids. With upstream work finished downstream, the downstream module calls its public command, under `litespec/core/backend-application#confirm-downstream-completion-through-an-upstream-command`.

**Example:** In the Claimwick product, the reporting module sends spending's public read-expense query and spending's public commands through the mediator, and follows spending's published facts. Spending sends nothing to reporting and answers no reporting fact.

**Reviewed for:** Does any module query, command, or react to a downstream module instead of sending upstream and following upstream facts? Look at the cross-module edges beside the module dependency graph.

### Run Every Spanning Process from Its Most Downstream Participant

**ID:** `litespec/core/backend-architecture#run-every-spanning-process-from-its-most-downstream-participant`

**Strength:** required

**Applies to:** artifact: command-handler, reaction, job

**Statement:** A process spanning modules MUST run from its most downstream participant, or from a process module that depends on every participant and holds no Contracts, through the participants' public commands, each in its own transaction, with choreography only where it creates no cycle.

**Rationale:** A spanning process takes one driver: the most downstream participant, which already depends on every other participant, or a process module that depends on all of them. The driver sends the participants' public commands and follows their facts, so each edge points upstream and the graph holds no cycle. A process module owns no aggregate, so it publishes no Contracts. Each step keeps its own transaction, so one refused step leaves the others committed, with their compensations named on the process record. Choreography stays allowed where it creates no cycle: two participants answering each other's facts depend on each other both ways.

**Example:** In the Claimwick product, the account-closure process runs from a process module that depends on spending and reporting, holds no Contracts, and runs the spending erase-company-data command and the reporting erase-company-data command, each in its own transaction. The period close still runs from reporting, which sends spending's public commands for each spending step and follows spending's facts.

**Checked by:** `litespec check` reports `process-step-invalid` for a process step whose `runs` is not a participant's public command, for a step `after` naming a missing step, and for a cycle in the step order.

### Keep Process Modules as Leaves

**ID:** `litespec/core/backend-architecture#keep-process-modules-as-leaves`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module with kind `process` MUST stay a leaf in the module graph, with no module depending on it and no Contracts project of its own.

**Rationale:** A process module depends on every participant it drives, so an edge into it points back toward the participants and closes a cycle. It owns no aggregate and publishes no data, so a Contracts project on it carries facts no reader needs.

**Example:** In the Claimwick product, the account-closure process module depends on spending and reporting and holds no Contracts. Spending and reporting send nothing to it and answer none of its facts.

**Checked by:** `litespec check` reports `module-dependency-invalid` for a dependency edge into a module with kind `process` and for a Contracts reference naming a process module.

### Keep Composition Modules as Leaves

**ID:** `litespec/core/backend-architecture#keep-composition-modules-as-leaves`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module with kind `composition` MUST stay a leaf in the module graph, with no module depending on it and no Contracts project of its own.

**Rationale:** A composition module reads other modules through their public queries and read models and writes nothing outside itself, so nothing builds on it. An edge into it turns a read-only view into a foundation other behavior rests on.

**Example:** In the Claimwick product, a spend-export composition module reads spending expenses through spending's public queries and builds the export file. No module sends to it and no module reacts to it.

**Checked by:** `litespec check` reports `module-dependency-invalid` for a dependency edge into a module with kind `composition` and for a Contracts project on one.

### Merge Modules That Need Each Other's Model

**ID:** `litespec/core/backend-architecture#merge-modules-that-need-each-others-model`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Two modules that need each other's model MUST merge into one module or move the shared concept into the module that owns it.

**Rationale:** Two modules that each take the other's model have no seam between them: whatever the boundary, each side reaches across it. Merging them into one module, or moving the shared concept into the module that owns it, gives every concept one owner and every relationship one direction, under `litespec/core/backend-architecture#give-every-module-relationship-one-direction`. Sharing identifiers through the Kernel hides the cycle while the split concept stays split.

**Example:** Two modules passing each other's identifiers both ways merge into one module, and the shared concept lives in one aggregate with one owner.

**Reviewed for:** Do any two modules take each other's model without merging or moving the shared concept? Look at the module pairs with edges both ways beside the module records.

## Conventions

None.
