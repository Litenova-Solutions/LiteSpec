# .NET Application Layer

**Stack:** dotnet
**Concern:** application

This page states how the Application layer of a .NET 11 backend organizes commands, queries, validators, reactions, and jobs on LiteBus. Application handlers stay thin and flat: load aggregates, invoke Domain behavior, stage changes, and return results while the pipeline handles validation, authorization, unit-of-work commits, outbox delivery, and refusal mapping.

## Concepts

### Flat Vertical-Slice Folders

Each command or query lives in a flat vertical-slice folder under `Application/{Aggregates}/{UseCase}/` (or `Application/Module/{UseCase}/` for module-wide operations):

```text
Application/
  Expenses/
    ApproveExpense/
      ApproveExpenseCommand.cs
      ApproveExpenseCommandResult.cs
      ApproveExpenseCommandValidator.cs
      ApproveExpenseCommandHandler.cs
  Reactions/
    OnExpenseApproved/
      SchedulePayoutOnExpenseApprovedEventHandler.cs
  Jobs/
    SendApproverReminders/
      SendApproverRemindersJob.cs
```

Large slices may group sub-types in optional `Inputs/`, `Outputs/`, or `Definitions/` subfolders. Public cross-module commands, queries, and results live in `{Product}.{Module}.Contracts/{Aggregates}/{UseCase}/`, while module-internal commands and queries stay `internal` inside `Application/`. Retired `Application/Settings/` folders are replaced by module-root `Options/` (`LS2103`), and vendor names stay out of Application (`LS2105`).

### Thin Handlers and Validators

Command handlers take only aggregate repositories, startup-validated `IOptions<T>`, or narrow ports and execute load, call Domain, stage, and return. Query handlers read through read repositories or projections without mutating state. Validators implement LiteBus structural input checks before Domain runs, and never inject repositories, sessions, mediators, or ports (`LS2064`).

## Standards

### Call Shared Logic Instead of Copying It

**ID:** `litespec/packs/dotnet/application#call-shared-logic-instead-of-copying-it`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, reaction, job

**Statement:** Application handlers, reactions, and jobs MUST call shared rules from aggregates, value objects, domain services, or rulebooks instead of duplicating method bodies across slices.

**Rationale:** Duplicating domain rules or projections across handlers creates divergent behavior on the next fix.

**Example:** Multiple invoice handlers delegate tax calculation to the module's VAT calculator rather than duplicating rate logic per handler.

**Checked by:** `litespec check` reports `logic-duplicate` for repeated multi-statement bodies across folders.

### Subscribe Each Reaction Handler to Its Declared Triggers

**ID:** `litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers`

**Strength:** required

**Applies to:** artifact: reaction

**Statement:** Event handlers marked with a reaction MUST subscribe to the exact event types declared in the reaction record's `triggeredBy` list.

**Rationale:** Reaction subscriptions stay synchronized with the specification so every declared trigger is handled and no undeclared subscription runs silently.

**Example:** `SchedulePayoutOnExpenseApprovedEventHandler` implements `IEventHandler<ExpenseApprovedDomainEvent>` matching `reaction/spending.schedule-payout`.

**Checked by:** `litespec check` reports `reaction-subscription-drift` and `reaction-trigger-unhandled`.

### Bind the Pipeline to the Pinned LiteBus APIs

**ID:** `litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis`

**Strength:** required

**Applies to:** artifact: any

**Statement:** Each module MUST wire commands, queries, contracts, LitePersist maps, and refusal mappings through the pinned LiteBus and LitePersist composition APIs in `{Module}Module`.

**Rationale:** One consistent pipeline across every module keeps unit-of-work commits, domain-event harvesting, outbox dispatch, and HTTP ProblemDetails translation predictable.

**Example:** `SpendingModule` registers commands, queries, contracts, LitePersist document/table maps, `LitePersistFaultRefusalOptions` constraint mappings, and `IRefusalProblemCatalog` entries.

**Reviewed for:** Does `{Module}Module` compose LiteBus, LitePersist, startup-validated `Options/`, and refusal mappings cleanly without duplicating host plumbing?

### Pass Explicit Mediation Settings to Nested Use Cases

**ID:** `litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases`

**Strength:** required

**Applies to:** artifact: reaction

**Statement:** A reaction or job that dispatches a nested command MUST pass explicit mediation settings carrying the intended execution identity rather than relying on ambient defaults.

**Rationale:** Explicit mediation settings make execution identity and tenant scope visible at the call site so background work never borrows an unintended caller identity.

**Example:** An outbox event handler dispatches a follow-up command with explicit `ExecutionIdentity.System` mediation settings scoped to the event's tenant.

**Reviewed for:** Does every reaction or job dispatching a nested command supply explicit mediation settings?

### Keep Nested Types in Inputs, Outputs, and Definitions Folders

**ID:** `litespec/packs/dotnet/application#keep-nested-types-in-models-and-definitions-folders`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** Each Application use-case folder MUST hold only recognized vertical-slice roles (`*Command`, `*Query`, `*Result`, `*Handler`, `*Validator`, and optional `Inputs/`, `Outputs/`, and `Definitions/` subfolders), with retired `Application/Settings/` folders forbidden.

**Rationale:** Recognized slice roles keep Application folders scannable and stop random helpers, settings bags, or domain types from leaking into use-case folders.

**Example:** `Application/Expenses/ListExpenses/` holds `ListExpensesQuery.cs`, `ListExpensesQueryResult.cs`, `ListExpensesQueryValidator.cs`, and `ListExpensesQueryHandler.cs`.

**Checked by:** `dotnet build` reports `LS5017` for unrecognized Application file roles, `LS2103` for retired `Application/Settings/` folders, and `LS2105` for vendor names in Application.

### Declare Each Pipeline Position Beside Its Message

**ID:** `litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** When a message declares explicit LiteBus pipeline definitions (authorization, audit, tenancy, idempotency, or holds), each definition MUST implement its typed LiteBus definition interface beside the message or in `Definitions/` rather than a raw `IMessageDefinition<T>`.

**Rationale:** Typed LiteBus definition interfaces enable compile-time validation and consistent pipeline registration.

**Example:** `ReimburseExpenseCommandIdempotencyDefinition` implements `IIdempotencyDefinition<ReimburseExpenseCommand>`.

**Reviewed for:** Do declared pipeline definitions use typed LiteBus definition interfaces beside their message?

### Stage Aggregates Through Single-Capability Repository Verbs

**ID:** `litespec/packs/dotnet/application#stage-aggregates-through-single-capability-repository-verbs`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** Command handlers MUST load aggregates through throwing `GetByIdAsync` or nullable `FindBy...Async` and stage mutations through `Store` or `Remove` on the aggregate's Domain repository, keeping commit and outbox staging in the pipeline.

**Rationale:** Consistent repository verbs keep handlers focused on orchestration while LitePersist and LiteBus own transactions and event harvesting.

**Example:** `ApproveExpenseCommandHandler` calls `GetByIdAsync`, invokes `expense.Approve(...)`, calls `_repository.Store(expense)`, and returns the result.

**Checked by:** `dotnet build` reports `LS2004`, `LS2016`, `LS2021`, `LS2043`, `LS2062`, `LS2067`, and `LS2076` for handler boundary, mediator, commit, or exception-handling violations.

## Conventions

None.
