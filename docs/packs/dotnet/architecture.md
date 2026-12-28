# .NET Architecture

**Stack:** dotnet
**Concern:** application

This page states how a .NET 11 backend organizes Kernel, Platform, modules, Contracts, verification suites, rulebooks, and hosts. Each project and folder has one clear role enforced by compiler references, `LiteSpec.Analyzers`, and `litespec check`.

## Concepts

### Solution and Module Shape

Each business module is a cohesive unit containing its implementation project, its sibling Contracts project, and its co-located `LiteVerify` verification project:

```text
apps/api/
  src/
    {Product}.Kernel/                        shared Domain bases, Money, PaymentProvider, typed-ID markers
    {Product}.Platform/                      shared LitePersist, LiteBus, HTTP, OpenAPI, and access plumbing
    Rulebooks/
      {Product}.Travel/                      rulebook model project
      {Product}.Travel.Germany/              variant rulebook set project
    Hosts/
      {Product}.WebApi/Program.cs            composition root
      {Product}.Worker/Program.cs            optional background host
  Modules/
    Spending/
      {Product}.Spending/
        SpendingModule.cs                    public composition entry point
        Options/                             public sealed *Options classes with SectionName
        Domain/                              concept-first aggregates, module-shared VOs, Exceptions/
        Application/                         flat vertical slices ({Aggregates}/{UseCase}/, Reactions/, Jobs/)
        ReadModels/                          optional query-shaped read models
        Ports/                               optional driven port interfaces
        Infrastructure/
          Persistence/{Aggregates}/          co-located *DocumentMap/*TableMap + *Repository
          Messaging/                         event translators and outbox wiring
          {Port}/                            external adapters
        WebApi/
          {Aggregates}/{UseCase}/            vertical-slice Endpoint + Request + Response
          Webhooks/{Vendor}/                 inbound vendor webhook translators
      {Product}.Spending.Contracts/          public typed IDs, refusal codes, permissions, public messages, module events
      {Product}.Spending.Verification/       co-located LiteVerify verification suite
```

## Standards

### Keep Closed Folder Sets at Every Level

**ID:** `litespec/packs/dotnet/architecture#keep-closed-folder-sets-at-every-level`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Kernel, Platform, module, Contracts, and rulebook projects MUST place files only inside their declared folder hierarchy without retired technical-bucket folders (`ValueObjects/`, `Values/`, `Entities/`, `Application/Settings/`, `Persistence/Maps/`, `Persistence/Repositories/`).

**Rationale:** Predictable folder layout lets both humans and agents locate aggregates, use cases, options, maps, repositories, and endpoints immediately without guessing.

| Level | Allowed folders and files |
|:---|:---|
| Kernel root | `Domain/`, `Values/`, `Auditing/` |
| Platform root | `Persistence/`, `Messaging/`, `Access/`, `Http/`, `Rulebooks/`, `Mcp/`, `Modules/` |
| Module root | `{Module}Module.cs`, `Options/`, `Domain/`, `Application/`, `ReadModels/`, `Ports/`, `Infrastructure/`, `WebApi/`, `Mcp/` |
| Module `Options/` | `public sealed` `*Options.cs` classes with `SectionName` |
| Module `Domain/` | `{Aggregates}/`, module-shared value objects and concept folders, `Exceptions/`, `Rulebooks/`, `Services/` |
| Module `Domain/{Aggregates}/` | `{Root}.cs`, `I{Root}Repository.cs`, aggregate value objects, concept subfolders, `Events/`, `Exceptions/` |
| Module `Application/` | `{Aggregates}/{UseCase}/`, `Module/{UseCase}/`, `Reactions/On{Fact}/`, `Jobs/{Job}/`, `Processes/{Process}/`, `Startup/` |
| Module `Infrastructure/Persistence/{Aggregates}/` | `{Root}DocumentMap.cs` or `{Root}TableMap.cs` co-located beside `{Root}Repository.cs` |
| Module `WebApi/` | `{Module}Endpoints.cs`, refusal catalog extensions, `{Aggregates}/{UseCase}/`, `Module/{UseCase}/`, `Webhooks/{Vendor}/` |
| Contracts root | `{Module}RefusalCodes.cs`, `{Module}Permissions.cs`, `{Aggregates}/` (typed IDs, `Events/`, public use cases) |

**Checked by:** `dotnet build` reports `LS2103` for retired technical-bucket folders and `LS3011` for empty comment-only C# files; `litespec check` reports `code-placement-drift`.

### Name No Business Identifier in the Platform

**ID:** `litespec/packs/dotnet/architecture#name-no-business-identifier-in-the-platform`

**Strength:** required

**Applies to:** artifact: any

**Statement:** The Platform project MUST NOT reference module projects or hard-code module business identifiers.

**Rationale:** Platform stays generic across every module; modules translate tenant or actor strings into domain identifiers at their own boundary.

**Example:** Platform tracks tenant identity generically while each module converts it to its own typed identifier.

**Checked by:** `dotnet build` reports `LS2055` for Platform code referencing module types or module names.

### Plug Modules into the Platform Through Contributions

**ID:** `litespec/packs/dotnet/architecture#plug-modules-into-the-platform-through-contributions`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each module MUST contribute its persistence maps, LiteBus handlers, refusal mappings, options, and endpoints to Platform registries rather than duplicating Platform plumbing.

**Rationale:** Shared infrastructure lives once in Platform while each module plugs in declarative registrations through `{Module}Module`.

**Example:** `SpendingModule` registers LitePersist maps, refusal constraint maps, startup-validated `Options/`, and Minimal API endpoints.

**Checked by:** `dotnet build` reports `LS2103` for retired folders and `LS2104` for `Options/*Options.cs` classes missing `public sealed` or `SectionName`.

### Keep Application Types in Their Layer Folders

**ID:** `litespec/packs/dotnet/architecture#keep-application-types-in-their-layer-folders`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Commands, queries, handlers, and validators MUST live under `Application/`, driven port interfaces under `Ports/{Port}/`, external adapters under `Infrastructure/{Port}/`, endpoints under `WebApi/`, and MCP tools under `Mcp/`.

**Rationale:** Separating layers by folder keeps dependencies one-way and prevents transport or database code from leaking into business logic.

**Example:** `Application/Expenses/ApproveExpense/` holds the command slice while `WebApi/Expenses/ApproveExpense/` holds its Minimal API endpoint and request/response DTOs.

**Checked by:** `dotnet build` reports `LS2018` for outer-layer leakage in `Ports/` or `WebApi/`, and `litespec check` reports `code-placement-drift`.

### Place Each Read Model in Its Top-Level Read Models Folder

**ID:** `litespec/packs/dotnet/architecture#place-each-read-model-in-its-top-level-read-models-folder`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Materialized read models (when a module declares them) MUST live under top-level `ReadModels/{Plural}/` with pure projections under `Projections/`.

**Rationale:** Keeping materialized views separate from write aggregates preserves CQRS separation and prevents write-side invariants from entangling reporting projections.

**Example:** `Claimwick.Reporting/ReadModels/ReimbursedExpenses/` holds the read document and its projections.

**Checked by:** `litespec check` reports `code-placement-drift` for misplaced read models.

### Expose Only Contracts and the Entry Point

**ID:** `litespec/packs/dotnet/architecture#expose-only-contracts-and-the-entry-point`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module project MUST expose only its `{Module}Module` composition entry point and `Options/*Options` configuration classes as `public`; cross-module data lives in `{Product}.{Module}.Contracts`.

**Rationale:** Minimizing public surface prevents other modules from coupling to internal Domain aggregates, handlers, or persistence classes.

**Example:** `Claimwick.Spending` exposes `SpendingModule` and `Options/SpendingOptions`; other modules reference `Claimwick.Spending.Contracts`.

**Checked by:** `dotnet build` reports `LS2028` for leaked public types in module projects.

### Keep Implementation Types Internal

**ID:** `litespec/packs/dotnet/architecture#keep-implementation-types-internal`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Aggregates, value objects, domain events, exceptions, repositories, handlers, validators, LitePersist maps, adapters, and endpoints in a module project MUST be `internal`.

**Rationale:** Internal visibility lets the compiler enforce module encapsulation while `InternalsVisibleTo` exposes types cleanly to `{Product}.{Module}.Verification`.

**Example:** `Expense`, `ExpenseDocumentMap`, `ApproveExpenseCommandHandler`, and `ApproveExpenseEndpoint` are `internal sealed`.

**Checked by:** `dotnet build` reports `LS2028` for public implementation types inside a module project.

### Reach Another Module Only Through Contracts

**ID:** `litespec/packs/dotnet/architecture#reach-another-module-only-through-contracts`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A module project MUST NOT reference another module's implementation project; cross-module communication goes strictly through sibling `.Contracts` projects.

**Rationale:** Referencing only `.Contracts` keeps the module dependency graph acyclic and enforces clean vertical boundaries.

**Example:** `Claimwick.Reporting` references `Claimwick.Spending.Contracts`, never `Claimwick.Spending`.

**Checked by:** `dotnet build` reports `LS2020` for cross-module implementation references.

### Publish Only Data from Each Contracts Project

**ID:** `litespec/packs/dotnet/architecture#publish-only-data-from-each-contracts-project`

**Strength:** required

**Applies to:** artifact: any

**Statement:** A `{Product}.{Module}.Contracts` project MUST publish only pure data contracts: typed identifiers, refusal code constants, permission constants, public commands/queries/results, and module integration events, with zero Domain logic or service interfaces.

**Rationale:** Data-only contracts stay lightweight, serializable, and safe for any consuming module or host to reference.

**Example:** `Claimwick.Spending.Contracts` contains `SpendingRefusalCodes`, `SpendingPermissions`, `ExpenseId`, `ReadExpenseQuery`, and `ExpenseReimbursedModuleEvent`.

**Checked by:** `dotnet build` reports `LS2009` and `LS2045` for invalid types in Contracts projects.

### Keep Each Identifier with Its Owner

**ID:** `litespec/packs/dotnet/architecture#keep-each-identifier-with-its-owner`

**Strength:** required

**Applies to:** artifact: value-object

**Statement:** Each aggregate's strongly typed identifier MUST live in its owning module's Contracts project (when shared across modules) or owning aggregate folder (when module-internal), never in the Kernel.

**Rationale:** Keeping business IDs in their owning module stops the Kernel from accumulating every entity in the system.

**Example:** `ExpenseId` lives in `Claimwick.Spending.Contracts/Expenses/ExpenseId.cs`.

**Checked by:** `litespec check` reports `code-placement-drift` for misplaced identifiers.

### Follow Layer Direction in Every File

**ID:** `litespec/packs/dotnet/architecture#follow-layer-direction-in-every-file`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Dependencies inside a module MUST point inward: `WebApi` and `Infrastructure` depend on `Application` and `Domain`; `Application` depends on `Domain`, `Ports`, and `Contracts`; `Domain` depends only on BCL, Kernel, Contracts, and rulebook models.

**Rationale:** Strict inward dependencies keep Domain pure and isolate transport and database changes to the edges.

**Example:** `WebApi/Webhooks/StripeBillingWebhook/` translates raw Stripe payloads into provider-agnostic Application commands without referencing Domain types.

**Checked by:** `dotnet build` reports `LS1001` and `LS2018` for inward-dependency violations.

### Keep Use Case Folders Isolated

**ID:** `litespec/packs/dotnet/architecture#keep-use-case-folders-isolated`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** One use-case folder in `Application/` or `WebApi/` MUST NOT reference another use-case folder's internal request, response, or handler types.

**Rationale:** Isolated vertical slices let any use case change or be removed without cascading edits across sibling use cases.

**Example:** `WebApi/Expenses/ApproveExpense/` owns its own `ApproveExpenseRequest` and `ApproveExpenseResponse` without importing DTOs from `SubmitExpense/`.

**Checked by:** `dotnet build` reports `LS2006` for cross-use-case type imports.

### Compile Each Rulebook as a Model Project with Its Set Projects

**ID:** `litespec/packs/dotnet/architecture#compile-each-rulebook-as-a-model-project-with-its-set-projects`

**Strength:** required

**Applies to:** artifact: rulebook-model, variant-set

**Statement:** Each rulebook MUST compile as one `{Product}.{Area}` model project paired with `{Product}.{Area}.{Variant}` variant set projects under `Rulebooks/`.

**Rationale:** Separating the rulebook model from jurisdictional variant sets keeps modules independent of country-specific tables.

**Example:** `Claimwick.Travel` defines shared lookup contracts while `Claimwick.Travel.Germany` supplies German rates.

**Checked by:** `litespec check` reports `code-placement-drift` for malformed rulebook projects.

### Reference Rulebook Models from Modules and Sets from Hosts

**ID:** `litespec/packs/dotnet/architecture#reference-rulebook-models-from-modules-and-sets-from-hosts`

**Strength:** required

**Applies to:** artifact: rulebook-model, variant-set

**Statement:** Project references MUST run only from modules to rulebook model projects, from variant sets to their model and Kernel, and from hosts to the active variant sets.

**Rationale:** Keeping modules decoupled from variant sets lets hosts compose jurisdictions without changing module code.

**Example:** `Claimwick.Spending` references `Claimwick.Travel`, while `Claimwick.WebApi` registers `Claimwick.Travel.Germany`.

**Checked by:** `litespec check` reports `rulebook-reference-invalid`.

### Keep Technical Capabilities in the Platform

**ID:** `litespec/packs/dotnet/architecture#keep-technical-capabilities-in-the-platform`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Cross-cutting technical capabilities (persistence setup, LiteBus configuration, HTTP ProblemDetails, OpenAPI transformers, and authentication plumbing) MUST live in `{Product}.Platform`.

**Rationale:** Centralizing technical infrastructure prevents modules from re-implementing serialization, refusal mapping, or middleware inconsistently.

**Example:** `Claimwick.Platform/Http/` provides shared ProblemDetails enrichment and OpenAPI schema transformers for all modules.

**Checked by:** `dotnet build` reports `LS2055` for business leakage in Platform.

### Register Each Module Through Its Entry Point

**ID:** `litespec/packs/dotnet/architecture#register-each-module-through-its-entry-point`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Every module MUST expose a public `{Module}Module` entry point at the module root that registers its repositories, options (`ValidateOnStart()`), LitePersist maps, LiteBus handlers, refusal mappings, and HTTP endpoints.

**Rationale:** One explicit entry point per module keeps host startup readable and verifies every repository and options class is wired cleanly.

**Example:** `SpendingModule` exposes `AddSpendingModule`, `RegisterSpendingPersistence`, `RegisterSpendingCommands`, `RegisterSpendingQueries`, `ConfigureSpendingRefusals`, and `MapSpendingEndpoints`.

**Checked by:** `litespec check` reports `di-registration-missing` and `options-validation-missing`.

### Place Each Process Orchestrator in Application Processes

**ID:** `litespec/packs/dotnet/architecture#place-each-process-orchestrator-in-application-processes`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Multi-step process orchestrators MUST live under `Application/Processes/{Process}/` and coordinate participants solely through public commands and events.

**Rationale:** Separating long-running sagas from single-transaction use cases keeps transaction boundaries explicit.

**Example:** `Application/Processes/CloseCompanyData/` dispatches per-module erasure commands in sequence.

**Checked by:** `litespec check` reports `process-step-invalid` and `dotnet build` reports `LS2021` for unauthorized mediator use.

### Keep Composition in Hosts

**ID:** `litespec/packs/dotnet/architecture#keep-composition-in-hosts`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Process composition (`AddPlatform`, module registration, middleware order, and endpoint mapping) MUST stay in host `Program.cs` and host wiring files, never inside Domain or Application.

**Rationale:** Keeping DI composition in hosts preserves clean layering and lets integration suites compose subsets of modules cleanly.

**Example:** `Claimwick.WebApi/Program.cs` wires Platform, registers each module entry point, and maps endpoints in explicit order.

**Checked by:** `litespec check` reports `di-registration-missing` and `options-validation-missing` for missing composition registrations.

## Conventions

None.
