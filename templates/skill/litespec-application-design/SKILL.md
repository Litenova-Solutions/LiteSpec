---
name: litespec-application-design
description: Design an Application use case, handler, reaction, job, read model, endpoint, MCP tool, port, or persistence slice in a LiteSpec .NET backend. Load before adding or restructuring Application types.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Application Design Skill

This skill designs the Application layer and its outer layers in a LiteSpec .NET backend, using the spending module of an expense product in every example.

It is version-locked to the LiteSpec release that synced it into `.agents/skills/`. When the copy drifts, `litespec sync --check` reports it.

Hand-written Application code lives only in the hand-written slots: the validator partial of slot 2, the custom handler partial of slot 3, and the module wiring partial of slot 4. Every other generated file is sealed and `litespec sync` owns it; never hand-edit a `.generated.cs` file.

## Hold Application in Seven Folders

A module Application folder holds only `UseCases/`, `Reactions/`, `Jobs/`, `Processes/`, `Notifications/`, `Settings/`, and `Startup/`. No `Contexts/` folder exists.

An application use case lives at `Application/UseCases/Expenses/ApproveExpense/`, and a query shared by the module lives at `Application/UseCases/ListExpenses/`.

A reaction lives at `Application/Reactions/OnExpenseSubmitted/`, and all reactions on one fact gather under `Reactions/On{Fact}/`. A job lives at `Application/Jobs/ReimburseExpenses/`.

## Shape One Use Case

A declarative use case is sealed generated code: `litespec sync` writes the message, the result, the handler, `Definitions/`, `Inputs/`, and `Outputs/` as `.generated.cs` files, and no hand-written companion may stand beside them.

When the use-case record sets `customHandler: true`, the generated handler declares `partial Task<TResult> ExecuteAsync(...)` and the hand-written `{UseCase}Handler.cs` beside it implements the body. An optional `{UseCase}Mappings.cs` holds the result projection past a few lines.

When the message has structural rules, the generated validator declares `partial void ValidateCrossFieldRules(...)` and the hand-written `{UseCase}Validator.cs` implements the cross-field rules. A message with no structural rules carries no validator file at all.

Complex sub-types of the message, the parsed shape, or the result live in `Models/` with one top-level type per file and namespaces ending in `.Models`.

## Place Read Models Apart from Their Persistence

A read model lives in the top-level `ReadModels/` folder as `ReadModels/ReimbursedExpenses/` with `ReimbursedExpense.cs`, the optional `ReimbursedExpenseKey.cs`, the `IReimbursedExpenseReader.cs` interface, the mandatory `Models/` subfolder, and the mandatory `Projections/` subfolder.

The projection is pure slot 6 hand-written code at `ReadModels/ReimbursedExpenses/Projections/ReimbursedExpenseOnExpenseReimbursedProjection.cs`: it computes the read document from the event and calls no store.

Its persistence reader is the 1:1 slot 6 pair at `Infrastructure/Persistence/ReadModelMappings/ReimbursedExpenses/ReimbursedExpenseReadModelReader.cs`, beside the sealed generated table configuration.

Nothing under `ReadModels/` calls a store, and no hand-rolled event handler writes a read model outside a pure projection.

A cross-module join, a rollup over history, or a composite screen reads the materialized view, while a flat indexed query reads `ReadModels/` through the read context directly.

## Hold Outer Layers Beside Application

A WebApi use case lives at `WebApi/Expenses/ApproveExpense/`. The endpoint is sealed generated code at `ApproveExpenseEndpoint.generated.cs`, with `Requests/` and `Responses/` holding sealed generated request and response types.

An endpoint binds each route and query identifier through `IParsable<TId>` with no raw `Guid`, receives the verified session and workspace from the shared binder, and returns compile-time `TypedResults`.

An MCP tool is sealed generated code at `Mcp/Expenses/ApproveExpense/ApproveExpenseMcpTool.generated.cs` beside generated `Inputs/` and `Outputs/`, never inside `WebApi/`. The external system behind a port is pure slot 7 hand-written code at `Infrastructure/{Port}/{Tech}{Port}Adapter.cs` with its wire `Models/`.

At the module root only `{Module}Module.cs` and the project file stand. `Generated/` holds only `.generated.cs` files. The generated module wiring is sealed; `{Module}Module.cs` is slot 4 and implements only `partial void ConfigureCustomAdapters(...)`.

Persistence configuration and repositories are sealed generated code under `Infrastructure/Persistence/{Aggregates}/`.

## Name Ports with the Closed Suffix Table

Every port under `Ports/{Port}/` names its folder `{Capability}{Role}` and its single interface `I{Capability}{Role}.generated.cs`, where `{Role}` is one of `Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, or `Provider`.

All signature DTOs live in `Ports/{Port}/Models/`. No DTO stands beside the interface.

Finding `LS2061` rejects every other shape: a `*Port` suffix, a bare noun, a plural suffix such as `*Readers`, a concrete class in `Ports/`, and an `AggregateRoot` parameter on a port method.

## Name Every Part After Its Owner

Each part name starts with its owner name, and concept subfolders group a `Models/`, `Inputs/`, `Outputs/`, `Requests/`, or `Responses/` folder past 10 files.

| Owner | Part name |
|---|---|
| `SubmitExpenseCommand`, `SubmitExpenseCommandResult` | `{Owner}{Part}` |
| `ListExpensesQuery`, `ListExpensesQueryResult` | `{Owner}{Part}` |
| `ExpenseSubmittedDomainEvent`, module and integration events | `{Owner}{Part}` |
| `ReimbursedExpense` | `{ReadModel}{Part}` |
| `ApproveExpenseRequest`, `ApproveExpenseResponse` | `{Owner}{Part}` |
| `ApproveExpenseMcpToolInput`, `ApproveExpenseMcpToolOutput` | `{Owner}{Part}` |

A module event contract is sealed generated code at `Contracts/Expenses/Events/ExpenseSubmittedModuleEvent.generated.cs`. No `On{Fact}/` folder exists under `Contracts/`.

## Follow the Handler Flows

A command handler loads through throwing `GetByIdAsync`, calls one root method, and stages with `Store`, and the pipeline commits. A declarative handler is generated sealed; a `customHandler: true` handler follows the same flow in its hand-written partial.

A query handler projects through the configured read context from `ReadModels/`, and stages, stores, and dispatches nothing.

Add an `ICommandParser` or `IQueryParser` beside the handler when the message carries raw primitives the handler must not parse.

An endpoint, an event handler, and a job hold the command mediator, and a handler holds the query mediator only to send another module public query with a declared `queries` edge.

A handler stages declared module and integration events, and the pipeline emits them after the commit; no handler sends a message and no validator sends anything.

The validator checks structural input, such as an empty title or a malformed identifier, before Domain runs. Each validator finding names the input member, a stable reason code, and a caller-safe message with no HTTP status, and the pipeline runs every validator and merges the findings.

## Guard Shared State and Shared Options

A command that guards cross-aggregate state carries its `{Message}HoldDefinition` class in the `Definitions/` subfolder beside the message.

The definition names the shared state the command guards and the patience the pipeline waits, taken after validation and released on completion.

The close-period command carries an exclusive hold over the spending period, so two closes of the same period serialize instead of interleaving.

Module options live in `Application/Settings/`, and a module-wide check that reads Domain policies and module options lives in `Application/Startup/`.

## Keep Outer Layers Inside Their SRP Budget

Finding `LS2078` caps every repository, read-model reader, adapter, and endpoint at 250 executable lines and 12 methods. When a file reaches the cap, split it by owner concept or move the composition to the caller; never grow a second catch-all file beside it.

## Prove with the Closed Test Projects

Tests live only in the closed test projects: `{Product}.{Module}.UnitTests` for every module with a `Domain/` folder, `{Product}.{Rulebook}.UnitTests` for every rulebook, `{Product}.Kernel.UnitTests`, `{Product}.IntegrationTests`, `{Product}.IntegrationTests.TestKit`, `{Product}.CrossModule.IntegrationTests`, `{Product}.AcceptanceTests`, `{Product}.ArchitectureTests`, and `{Product}.WithheldTests` for the withheld proofs under `.litespec/proof/withheld/`.

Every test class ends in one closed role suffix, such as `DomainTests`, `PipelineTests`, `HttpTests`, `AdapterTests`, or `ScenarioTests`. A bare `*Tests.cs` file is forbidden in every test project.

## Refuse Six Shortcuts

Each pair shows the shortcut first and the design second.

Do not register message contracts by hand. BAD:

```csharp
Contracts.Register(new SubmitExpenseContract());
```

GOOD: mark the message contract and let `litespec sync` generate the sealed registration, so the module root keeps only wiring.

Do not write a read model with a hand-rolled event handler. BAD:

```csharp
public sealed class ReimbursedExpenseWriter : IEventHandler<ExpenseReimbursedDomainEvent> { ... }
```

GOOD: keep a pure projection beside the read model that computes the document from the event with zero store calls, and let its 1:1 reader in `ReadModelMappings/` serve the reads.

Do not read inside a loop. BAD:

```csharp
foreach (var id in expenseIds) { var row = await session.LoadAsync(id, cancellationToken); ... }
```

GOOD: load the listed identifiers once before the loop, then iterate the loaded rows.

Do not stage two aggregates through one repository. BAD:

```csharp
public interface IExpenseRepository { void Store(Expense expense); void Store(Employee employee); }
```

GOOD: keep one sealed generated repository per aggregate root, each exposing only its own aggregate and Domain types.

Do not adapt an MCP tool inside `WebApi/Expenses/ApproveExpense/ApproveExpenseMcpAdapter.cs`. GOOD: let `litespec sync` generate `ApproveExpenseMcpTool.generated.cs` in `Mcp/Expenses/ApproveExpense/` with its own `Inputs/` and `Outputs/`, and keep any external adapter in `Infrastructure/{Port}/`.

Do not return untyped results with raw identifiers. BAD:

```csharp
app.MapPost("/expenses/{id}", (Guid id) => Results.Ok(...));
```

GOOD: bind `ExpenseId` through `IParsable<ExpenseId>`, take the verified workspace from the shared binder, and return `TypedResults` from the sealed generated endpoint.
