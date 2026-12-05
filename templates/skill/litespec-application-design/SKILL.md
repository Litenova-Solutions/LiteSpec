---
name: litespec-application-design
description: Design an Application use case, handler, reaction, job, read model, endpoint, MCP tool, port, or persistence slice in a LiteSpec .NET backend. Load before adding or restructuring Application types.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# Application Design Skill

This skill designs the Application layer and its outer layers in a LiteSpec .NET backend, using the spending module of Claimwick, the expense product, in every example.

It is version-locked to the LiteSpec release that synced it into `.agents/skills/`. When the copy drifts, `litespec agent sync --check` reports it.

## Hold Application in Five Folders

A module Application folder holds only `UseCases/`, `Reactions/`, `Jobs/`, `Settings/`, and `Startup/`.

An application use case lives at `Application/UseCases/Expenses/ApproveExpense/`, and a query shared by the module lives at `Application/UseCases/ListExpenses/`.

A use-case folder holds the message, the result, the handler, and the validator when the message has structural rules, beside optional `Definitions/`, `Inputs/`, and `Outputs/` subfolders.

A reaction lives at `Application/Reactions/OnExpenseSubmitted/SubmitExpenseOnExpenseSubmittedHandler.cs`, and all reactions of the module gather under `Reactions/On{Fact}/`.

A job lives at `Application/Jobs/ReimburseExpenses/` with `ReimburseExpensesJob.cs`, `ReimburseExpensesSchedule.cs`, and the optional `ReimburseExpensesSelection.cs`.

Complex sub-types of the message, the parsed shape, or the result live in `Models/` with one top-level type per file and namespaces ending in `.Models`.

Pipeline definition classes live in `Definitions/` with one file per definition and namespaces ending in `.Definitions`, and the matching `Contracts/` and `WebApi/` use-case folders mirror the same `Models/` shape.

## Place Read Models Apart from Their Persistence

A read model lives in the top-level `ReadModels/` folder as `ReadModels/ReimbursedExpenses/` with `ReimbursedExpense.cs`, the optional `ReimbursedExpenseKey.cs`, the `IReimbursedExpenseReader.cs` interface, the mandatory `Models/` subfolder, and the mandatory `Projections/` subfolder.

Its persistence lives in `Infrastructure/Persistence/ReadModels/ReimbursedExpenses/` with `ReimbursedExpenseConfiguration.cs` for the table, the key, and the SQL indexes, the optional `ReimbursedExpenseReader.cs`, and the optional rebuild source.

Nothing under `ReadModels/` calls a store, and no hand-rolled event handler writes a read model outside a pure projection.

A cross-module join, a rollup over history, or a composite screen reads the materialized view, while a flat indexed query reads `ReadModels/` through the read context directly.

## Hold Outer Layers Beside Application

A WebApi use case lives at `WebApi/Expenses/ApproveExpense/` with `ApproveExpenseEndpoint.cs`, the optional `ApproveExpenseRequest.cs` and `ApproveExpenseResponse.cs`, and the `Requests/` and `Responses/` subfolders.

An endpoint binds each route and query identifier through `IParsable<TId>` with no raw `Guid`, receives the verified session and workspace from the shared binder, and returns compile-time `TypedResults`.

An MCP tool lives at `Mcp/Expenses/ApproveExpense/` with `ApproveExpenseMcpTool.cs` beside optional `Inputs/` and `Outputs/`, never inside `WebApi/`.

A port lives at `Ports/ExpenseStore/` with `IExpenseStore.cs` and a `Models/` subfolder, with concept subfolders past 10 files, no nested records, and no EF Core reference.

Persistence lives in `Infrastructure/Persistence/` with one folder per owned aggregate, one `ReadModels/` folder per read model, and the `Settings/` folder.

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

An event part lives in `Models/` under `Contracts/Expenses/OnExpenseSubmitted/`, and every event part has its model beside the event.

## Follow the Handler Flows

A command handler loads through throwing `GetByIdAsync`, calls one root method, and stages with `Store`, and the pipeline commits.

A query handler projects through the configured read context from `ReadModels/`, and stages, stores, and dispatches nothing.

Add an `ICommandParser` or `IQueryParser` beside the handler when the message carries raw primitives the handler must not parse.

Add a `{UseCase}Mappings` class beside the handler when the outbound result projection runs past a few lines.

An endpoint, an event handler, and a job hold the command mediator, and a handler holds the query mediator only to send another module public query with a declared `queries` edge.

A handler stages declared module and integration events, and the pipeline emits them after the commit; no handler sends a message and no validator sends anything.

The validator checks structural input, such as an empty title or a malformed identifier, before Domain runs, and a message with no structural rules carries no validator.

Each validator finding names the input member, a stable reason code, and a caller-safe message with no HTTP status, and the pipeline runs every validator and merges the findings.

## Guard Shared State and Shared Options

A command that guards cross-aggregate state carries its `{Message}HoldDefinition` class in the `Definitions/` subfolder beside the message.

The definition names the shared state the command guards and the patience the pipeline waits, taken after validation and released on completion.

The Claimwick close-period command carries an exclusive hold over the spending period, so two closes of the same period serialize instead of interleaving.

Module options live in `Application/Settings/`, and a module-wide check that reads Domain policies and module options lives in `Application/Startup/`.

## Refuse Six Shortcuts

Each pair shows the shortcut first and the design second.

Do not register message contracts by hand. BAD:

```csharp
Contracts.Register(new SubmitExpenseContract());
```

GOOD: mark the message contract and let `litespec sync` generate the registration, so the module root keeps only wiring.

Do not write a read model with a hand-rolled event handler. BAD:

```csharp
public sealed class ReimbursedExpenseWriter : IEventHandler<ExpenseReimbursedDomainEvent> { ... }
```

GOOD: keep a pure projection beside the read model that computes the document from the event with zero store calls.

Do not read inside a loop. BAD:

```csharp
foreach (var id in expenseIds) { var row = await session.LoadAsync(id, cancellationToken); ... }
```

GOOD: load the listed identifiers once before the loop, then iterate the loaded rows.

Do not stage two aggregates through one repository. BAD:

```csharp
public interface IExpenseRepository { void Store(Expense expense); void Store(Employee employee); }
```

GOOD: keep one repository per aggregate root, each exposing only its own aggregate and Domain types.

Do not adapt an MCP tool inside `WebApi/Expenses/ApproveExpense/ApproveExpenseMcpAdapter.cs`. GOOD: place `ApproveExpenseMcpTool.cs` in `Mcp/Expenses/ApproveExpense/` with its own `Inputs/` and `Outputs/`.

Do not return untyped results with raw identifiers. BAD:

```csharp
app.MapPost("/expenses/{id}", (Guid id) => Results.Ok(...));
```

GOOD: bind `ExpenseId` through `IParsable<ExpenseId>`, take the verified workspace from the shared binder, and return `TypedResults`.
