# .NET Application Layer

**Stack:** dotnet
**Concern:** application

Application code in a .NET 11 backend sends commands and queries through mediators from LiteBus, the pinned messaging library. It is for developers who write command handlers, query handlers, reactions, and jobs. A handler that reaches past its three steps takes over work the pipeline owns, so each handler loads, calls, and stages, and the pipeline does the rest.

## Concepts

### Commands, Queries, and Mediators

A command is a message that changes business state, and a query reads from a read model without changing state. Commands travel through `ICommandMediator` and queries through `IQueryMediator`, so the write path and the read path stay visibly separate at every call site. The command pipeline around the handler runs validation, authorization, the handler itself, and then one commit. The LiteBus version comes from the manifest, and commands and queries keep their separate entry points in every project.

An endpoint, an event handler, and a job hold the command mediator. A command handler, query handler, reaction, or job holds the query mediator for one purpose: sending another module public query with a declared `queries` edge. A validator, step, or domain type sends nothing, no type in a module project publishes an event, and no type outside the platform holds the event mediator.

```csharp
internal sealed class ApproveExpenseCommandHandler
    : ICommandHandler<ApproveExpenseCommand, ApproveExpenseCommandResult>
{
    private readonly IExpenseRepository _expenseRepository;

    public ApproveExpenseCommandHandler(IExpenseRepository expenseRepository)
    {
        _expenseRepository = expenseRepository;
    }

    public async Task<ApproveExpenseCommandResult> HandleAsync(ApproveExpenseCommand command, CancellationToken cancellationToken)
    {
        var expense = await _expenseRepository.GetByIdAsync(command.ExpenseId, cancellationToken);
        expense.Approve(command.ApproverId, command.HandledAt);
        _expenseRepository.Store(expense);
        return new ApproveExpenseCommandResult(expense.Id);
    }
}
```

In Claimwick, approving an expense sends `ApproveExpenseCommand` through `ICommandMediator`: validators check the input, the pipeline authorizes the approver, the handler records the approval, and one commit stores it. The message carries the pipeline-stamped timestamp as `HandledAt`, so the handler stamps decisions without reading a clock.

A validator checks structural input, such as an empty title or a malformed identifier, before Domain runs. The `validators` sync target emits sealed `{Message}Validator.generated.cs` from `inputs[]` (required fields, choices, file `contentTypes` and `maxSize`, unique row fields, and required nested rows), exposing `partial void ValidateCrossFieldRules(TMessage message, List<ValidationFailure> failures)` for optional hand-written cross-field checks in `{Message}Validator.cs` and returning `Validity.Valid` when empty. Each finding names the input member, a stable reason code, and a caller-safe message, with no HTTP status. A message with no structural rules carries no validator, and a validator with no cross-field checks carries no hand-written companion.

A query handler projects through the configured read context, applying filter, scope, ordering, and limit before materialization. A Marten project uses `IQuerySession`; an EF Core project uses the project's read-only `IReadDbContext`, backed by `DbContext`. EF Core value converters translate typed identifiers and value objects inside LINQ queries, while raw SQL binds their underlying values. The handler takes no repository and stages, stores, deletes, or dispatches nothing. A read that writes makes retries and caching unsafe: repeating the query would repeat the write. An audited read is the pipeline work, not the handler. Read models the module keeps locally live in the top-level `ReadModels/` folder, and reporting queries read them instead of aggregate repositories.

A simple declarative handler is sealed generated code in `{UseCase}Handler.generated.cs` with zero hand-written companion allowed. Only a use case whose YAML record sets `customHandler: true` generates a partial handler exposing `partial Task<TResult> ExecuteAsync(...)`, implemented once in hand-written `{UseCase}Handler.cs` beside it, plus optional `{UseCase}Mappings.cs`. A hand-written handler file without `customHandler: true` on the use-case record is forbidden.

### Inputs, Outputs, and Definitions Inside Use Case Folders

An Application use-case folder holds the message, the result, the handler, the validator when the message has structural rules, the optional parser and mapping, and the pipeline definition classes in `Definitions/`. A context loader is strictly optional and reserved for two genuine cases only: a read snapshot shared across two or more LiteBus pipeline stages, such as an authorization or policy check and the handler, or a complex multi-aggregate or cross-module read snapshot that keeps a command handler focused on its write transition. Only a use case in one of those cases carries sealed generated `{UseCase}Context.generated.cs` and `{UseCase}ContextLoader.generated.cs` (`IMessageContextLoader<TMessage, TContext>`) inside its single use-case folder (`Application/UseCases/{Segment}/{Stem}/`).

An ordinary single-aggregate command or query carries no boilerplate `{UseCase}Context` and `{UseCase}ContextLoader` pair just to move repository reads out of the handler; the handler injects its repositories or readers directly instead. Legacy shared `Application/Contexts/` folders are retired and forbidden (`code-placement-drift`), and repository-bag interfaces stay forbidden.

An optional `{Message}Parser` with its `Parsed{UseCase}` shape turns raw primitives into Domain values beside the handler, and an optional `{UseCase}Mappings` class holds pure inbound command-to-domain-input mapping and outbound result projections. Flat message and result sub-types beside the handler, nested types inside messages and results, behavior or services inside `Inputs/` or `Outputs/` pure data types (`LS3009`), unrecognized Application types (`LS5017`), and invented flat helpers are not allowed: every part lives in `Inputs/` or `Outputs/` as a standalone top-level `sealed class` data carrier with an explicit constructor and `{ get; init; }` properties and zero nested types.

Complex sub-types of the message and the parsed shape live in an `Inputs/` subfolder with one top-level type per file and namespaces ending in `.Inputs`, and complex sub-types of the result live in an `Outputs/` subfolder with one top-level type per file and namespaces ending in `.Outputs`, each subfolder created only when it holds a part. Each holds files only until past 10 files, when one level of concept subfolders groups them further.

The pipeline definition classes live in an optional `Definitions/` subfolder with one file per definition and namespaces ending in `.Definitions`, including the `{Message}HoldDefinition` when the record declares cross-aggregate guards. The matching `Contracts/` use-case folder holds `Inputs/` and `Outputs/` subfolders when it holds their parts, and the matching `WebApi/` use-case folder holds `Requests/` and `Responses/` subfolders when it holds their parts, with the same one-file-per-type shape.

In Claimwick, the list-expenses result item lives as one file in the use-case `Outputs/` subfolder, its parsed cursor lives as one file in `Inputs/`, and the reimburse-expense authorization, audit, tenancy, and idempotency definitions live as four files in its `Definitions/` subfolder.

### Parse Raw Input Beside the Handler

A message that carries raw primitives the handler must not parse itself carries an optional parser beside the message: `ICommandParser<TCommand, TParsed>` for a command and `IQueryParser<TQuery, TParsed>` for a query, each checked as an `IMessageParser<TMessage, TParsed>` implementation. The parser completely owns raw primitive conversion into the `Parsed{UseCase}` shape as a standalone top-level `sealed class` pure data type with an explicit constructor and `{ get; init; }` properties carrying `<implements>{useCaseId}#parsed</implements>` (with complex sub-types as standalone top-level files in `Inputs/`), and the handler reads `IParsedMessage<TParsed>` without re-parsing raw text. The parser is strictly pure and structural: zero repositories, read contexts, mediators, rulebooks, or ports, and no invariant decisions. A message that needs no parsing carries no parser.

```csharp
internal sealed class ListExpensesQueryParser
    : IQueryParser<ListExpensesQuery, ParsedListExpenses>
{
    public ParsedListExpenses Parse(ListExpensesQuery query) =>
        new(ExpenseCursor.Parse(query.PageToken), ExpenseFilters.Parse(query.FilterText));
}
```

In Claimwick, the list-expenses parser turns the raw page token and filter text into the pagination cursor and filter values, and the handler pages the store with the parsed cursor without touching the raw text.

### Map Inputs and Results Beside the Handler

Pure inbound command-to-domain-input mapping and non-trivial outbound result projection live in an optional `{UseCase}Mappings` class beside the handler instead of in the handler body or in the message pipeline. The mapping is strictly pure and synchronous: zero task returns, zero repository, session, or mediator parameters, zero rulebook calls, zero Domain refusal throws, zero file rendering (such as XML, CSV, or JS generation), and zero filtering or aggregation. Simple one-line input or result constructions stay inline in `HandleAsync`.

```csharp
internal static class ListExpensesMappings
{
    public static ListExpensesQueryResultItem Map(ExpenseRow row) =>
        new(row.ExpenseId, row.EmployeeId, row.Amount, row.Status);
}
```

In Claimwick, the list-expenses mapping turns each stored row into its result item, and the handler returns the mapped rows without formatting them itself.

### Guard Shared State with a Hold Definition

A command that guards cross-aggregate state carries its `{Message}HoldDefinition` class in the `Definitions/` subfolder beside the message, emitted by `pipeline-definitions` from `consistency.holdMode` (`exclusive`, `shared`, or `multiple`), `consistency.holdKey`, and `consistency.patience`. The definition names the shared state the command guards and the patience the pipeline waits, taken after validation and released on completion, with a timeout ending as a conflict. A shared hold lets readers overlap, while an exclusive hold serializes writers over the guarded state. A complex key is stated in full in the definition the record generates, with no partial companion for key selection.

```csharp
internal sealed class ClosePeriodCommandHoldDefinition : IHoldDefinition<ClosePeriodCommand>
{
    public HoldSpecification Hold => HoldSpecification.Exclusive(
        key: $"spending-period:{Period.Code}",
        patience: TimeSpan.FromSeconds(30));
}
```

In Claimwick, the close-period command carries its hold definition with an exclusive hold over the spending period, so two closes of the same period serialize instead of interleaving.

### Keep Read Models in a Top-Level Layer

A read model lives as an optional first-class layer in the top-level `ReadModels/` folder of the module that declares it, created only in modules that declare a read model. `Application/` keeps only behavior and use-case slices. A read model holds only its flat document, its optional composite key, its `Models/` sub-types when it holds them, its pure projections in `Projections/` when it follows a source event, and its optional reader:

```text
Modules/Claimwick.Reporting/
  Domain/                                      write model: aggregates, value objects, invariants, domain events
  ReadModels/                                  read model: created only when the module declares read models
    ReimbursedExpenses/
      ReimbursedExpense.cs                     flat read-model document, query-shaped, no invariants
      ReimbursedExpenseKey.cs                  optional composite key record, omit for one typed id
      IReimbursedExpenseReader.cs              optional narrow interface, only when store-specific SQL is needed
      ReimbursedExpenseOnExpenseReimbursedProjection.cs  pure projection, zero store or input-output calls
  Ports/                                       driven boundaries: interfaces with Models/
  Application/                                 use cases: commands, queries, reactions, jobs, startup checks
  Infrastructure/
    Persistence/
      ReadModelMappings/
        ReimbursedExpenses/
          ReimbursedExpenseConfiguration.cs    table, key, and SQL indexes
          ReimbursedExpenseReader.cs           optional implementation of the reader interface
          ReimbursedExpenseBackfillSource.cs   optional rebuild source for backfills
  WebApi/                                      HTTP endpoints
  Mcp/                                         MCP tools
```

Two-tier placement decides the home. A view with one owning module lives in that module's `ReadModels/` folder, fed by its own domain events or by upstream Contracts events. A view with no single domain owner, such as a workspace dashboard, an accountant overview, a global search, or an executive report spanning modules, lives in a dedicated read-only module with `ReadModels/`, `Application/`, `Infrastructure/`, and `WebApi/` and no `Domain/`, subscribing only to published facts and referenced by no other module.

Layer references stay strict: `ReadModels/` references the Kernel, Contracts identifiers, its own module `Domain/` events and closed-set value types, and the projection abstractions, and never `Application/`, `Ports/`, `Infrastructure/`, `WebApi/`, `Mcp/`, repositories, the read context, or mediators. `Domain/` never references `ReadModels/`. `Application/` reads `ReadModels/` directly through the read context, or through the optional reader interface (`cross-module-readers` emits `I{Model}Reader` in Contracts and its Marten or EF Core implementation in `Infrastructure/Readers/`) instead of raw `mt_doc_*` SQL lookups. The `read-model-projectors` sync target generates sealed `IEventHandler<TEvent>` handlers and `IEnrichedProjection` enrichers applying `from`, `accumulate` (`latest`, `sum`, `count`), `erasedBy`, and `removedBy`.

### Choose the Cheapest Current Read

A read that needs another module's data takes the cheapest path that stays current enough, stopping at the first step that fits:

1. Same module, flat indexed write table, no heavy historical rollup: a direct query over `IReadDbContext`.
2. Independent widgets from different modules on one screen: screen composition calling each owner query.
3. One or two live scalar checks from an upstream module where zero lag is legally required: a live Contracts query through `IQueryMediator`.
4. Cross-module joins or matching, SQL pagination over nested aggregate children, or fast rollups over years of history: an event-driven read model in `ReadModels/` with the projection library, carrying `[DispatchImmediately]` for interactive screens, placed in the owning module's `ReadModels/` folder or in a dedicated read-only module when no single domain module owns the view.

In Claimwick, the reimbursed-expenses list reads its reporting read model filled from the spending expense-reimbursed event, while a reimbursement command checks the current expense through the spending public read-expense query because the money decision needs zero lag.

### Build on Three Reference Patterns

Three patterns cover the coordination cases that recur across products:

1. Context-heavy synchronous command: `ICommandParser<TCommand, TParsed>` plus the hold definition plus ordinary sibling aggregate repositories plus a pure Domain policy decider plus a thin handler reading `IParsedMessage<TParsed>`. In Claimwick, the close-period command parses its raw period text, takes an exclusive hold over the spending period, loads the period expenses through their repositories, and a Domain policy decides the close.
2. Set-wide invariant command: a register or coordinator aggregate holding versioned state when one owner can serialize the set, or a shared or exclusive hold when the set spans owners. In Claimwick, the close-period command over one spending period takes an exclusive hold over that period, while a recurring multi-module pay run serializes through a coordinator aggregate holding the run state and version.
3. Composite analytical screen: a materialized `ReadModels/` view with the projection library plus `IQueryParser` for cursor and filter parsing plus the optional `{UseCase}Mappings` plus screen composition from owner queries. In Claimwick, the reimbursed-expenses screen pages its reporting read model, parses its page token through its query parser, shapes rows through its mapping, and composes the spending public query for the live totals.

### Module Startup Validation

A module-wide check that reads Domain policies and module options lives in `Application/Startup/`. The host runs these validators during composition, before it reports readiness, so an invalid policy or option combination stops the process with a named cause. A startup validator holds no command, query, reaction, or job behavior; that behavior stays in its use-case folder.

### Reactions and Their Entry Points

A reaction answers a domain event of its own module, a module event, or an inbound integration event in one class that carries one mark naming its reaction record, and it sends at most one command. The class sits in the `Application/Reactions/On{Fact}/` folder named for the fact it answers, whatever the reaction answers: a local handler, a cross-module outbound handler, a notification send, or an external-system call. It honors the record `reads`, its idempotency, and its `onFailure`, and it writes no aggregate directly: a reaction that needs a write sends one command.

Each handler subscribes by implementing its event-handler interface for one event type. The reaction record states the facts its handlers answer in `triggeredBy`, so a handler subscribed to an event the record omits answers a fact nobody reviewed, while a named trigger with no subscribed handler is a promise the code does not keep. The check resolves each subscribed type through the event own mark, so the mark on the event class is the link the reader follows. Under per-handler delivery, each handler gets its own envelope, so one failing handler retries alone, and the subscriber name keeps envelopes reaching the handler after the class is renamed. LiteBus validates the names at composition.

```csharp
// Spending/Application/Reactions/OnExpenseSubmitted/SendApproverRemindersOnExpenseSubmittedEventHandler.cs
/// <implements>reaction/spending.send-approver-reminders-on-expense-submitted</implements>
internal sealed class SendApproverRemindersOnExpenseSubmittedEventHandler
{
    // Answers domain-event/expense.submitted by sending the approval reminder.
}
```

A command handler changes its aggregate and returns; it dispatches nothing. The aggregate raises its facts, and the outbox stages them in the same commit through `outbox.StageCollectedEvents()`. The `outbox-wiring` sync target emits `IDomainEventTranslator<T>` classes delegating to `From` while preserving message identities across retries, alongside `ConfigureGeneratedOutbox`, `ContributeGeneratedRefusals`, `ConfigureGeneratedLiteBus`, and `VerifyEventProducers`. After that commit, `reaction-dispatch` generates sealed event handlers, job schedules, and process orchestrators such as `CloseCompanyDataProcessOrchestrator.generated.cs` dispatching `sends`, `calls`, and `runs` through `ICommandMediator` and generated cross-module command dispatch factories. Constructing another module's command directly without the generated factory reports `LS2072` (`RawCrossModuleCommandConstruction`), and `telemetry-wiring` stamps `litespec.use_case`, `litespec.rules`, and `litespec.refusal` onto mediation spans and counters.

```csharp
// Claimwick.Spending.Contracts/Expenses/Events/ExpenseReimbursedModuleEvent.generated.cs
public sealed class ExpenseReimbursedModuleEvent
{
    public ExpenseReimbursedModuleEvent(ExpenseId expenseId, EmployeeId employeeId, Money amount, DateTimeOffset reimbursedAt)
    {
        ExpenseId = expenseId;
        EmployeeId = employeeId;
        Amount = amount;
        ReimbursedAt = reimbursedAt;
    }

    public ExpenseId ExpenseId { get; init; }

    public EmployeeId EmployeeId { get; init; }

    public Money Amount { get; init; }

    public DateTimeOffset ReimbursedAt { get; init; }

    public static ExpenseReimbursedModuleEvent From(ExpenseReimbursedDomainEvent fact) =>
        new(fact.ExpenseId, fact.EmployeeId, fact.Amount, fact.ReimbursedAt);
}
```

A handler whose effect the caller reads when the command returns, such as a read-model projection the next screen reads, carries `[DispatchImmediately]`, and the outbox registers immediate dispatch with a ten-second timeout and a thirty-second fallback delay. LiteBus dispatches those envelopes in process after the unit of work commits and before `SendAsync` returns, so the caller reads its own write. A failed or timed-out dispatch stays with the outbox processor retry, and the command outcome stays unchanged. The deployment reports the immediate dispatch count with its outcome tag and the immediate dispatch duration beside the outbox backlog indicators, through the counter `litebus.outbox.immediate_dispatch.count` and the histogram `litebus.outbox.immediate_dispatch.duration`.

### Jobs That Resume

A scheduled or one-off job runs as one hosted operation carrying one mark naming its job record. It sits in its own `Application/Jobs/{Job}/` folder with its `{Job}Job.cs`, `{Job}Schedule.cs`, and optional `{Job}Selection.cs` (implementing `IRecurringCommandBatchSource<TCommand>` when dispatching recurring command batches). It registers on the declared WebApi or Worker execution host and honors its record selection, batch size, lease, and cursor, so a restart resumes where the last run stopped instead of reprocessing or skipping items. It sends its one command once per selected item, and records its evidence where the record states.

```csharp
/// <implements>job/spending.erase-expired-personal-data</implements>
internal sealed class EraseExpiredPersonalDataHost
{
    // Lives in Spending/Application/Jobs/EraseExpiredPersonalData/.
    // Selects the expired expenses and sends one erase command per expense, resuming from its cursor.
}
```

The host verifies its durable surface when it composes. Every durable message contract survives a serialize-and-deserialize round trip with its identifiers intact; every domain event the outbox stages has a handler or an explicit ignore; and the rule table the product loads validates fully and covers every date in use.

A startup failure names the contract or row, so the breakage points at its fix, and composition itself runs the verification on every boot, so no dedicated tests carry it. In Claimwick, composition builds one instance of each durable contract, serializes and deserializes it, and compares the identifiers; when the expense-reimbursed envelope loses its expense identifier in the round trip, startup fails with a message naming that contract.

### Idempotent Resumable Jobs and Time Zones

A job selects items, sends one command per item with an idempotency key derived from the occurrence, and keeps a cursor so a restart resumes. The key ties the command to the occurrence it serves: the same occurrence selected again replays or turns away instead of running twice. The cursor records the last processed item, and each batch stores its cursor before reading the next one.

Business-local times schedule in the business time zone while instants store in UTC. The job converts the stored UTC instant to the business zone to decide what is due, and the command carries the UTC instant the handler stamps. A reminder due at nine in the morning in Berlin fires at nine in Berlin in winter and in summer alike, while the stored `HandledAt` stays a UTC instant the audit trail compares directly.

```csharp
internal sealed class SendApproverReminderHost
{
    private static readonly TimeZoneInfo Berlin =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

    // Selects one batch of submitted expenses past the reminder window,
    // sends one command per expense, and stores the cursor before the next batch.
    public async Task RunBatchAsync(
        ICommandMediator commands,
        IExpenseReminderSelection selection,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        var todayLocal = TimeZoneInfo.ConvertTime(nowUtc, Berlin).Date;

        foreach (var item in selection.NextBatch())
        {
            var key = $"reminder:{item.ExpenseId.Value}:{todayLocal:yyyy-MM-dd}";
            await commands.SendAsync(
                new SendApproverReminderCommand(item.ExpenseId, nowUtc, key),
                cancellationToken);
        }

        selection.StoreCursor();
    }
}
```

### Inline Effects and Compensation

An effect whose consumer reads it before the command returns declares `timing: inline` on its `sends` or `calls` entry, and the outbox dispatches it in process after the commit and before `SendAsync` returns. An inline effect that changes state the command also leaves behind names its undo or reconciliation in `compensation`; `litespec check` reports `effect-compensation-missing` when an inline `sends` or `calls` effect declares no `compensation`.

## Standards

### Bind Command Handlers to Load, Call, and Stage

**ID:** `litespec/packs/dotnet/application#bind-command-handlers-to-load-call-and-stage`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** A command handler MUST load or create one aggregate through its repository, call one domain method on it, stage it, and return the result.

**Rationale:** The handler body has three steps: the load or creation, the one domain call, and the stage. The throwing `GetByIdAsync` serves loads behind a command that continues, and the nullable `FindBy...Async` serves lookups where absence is normal. Messages, provider calls, and writes to other aggregates run in event handlers after the commit, and the commit itself stays a pipeline stage with validation, authorization, idempotency, audit, and holds. The handler takes the query mediator for one purpose: sending another module public query with a declared `queries` edge.

**Example:**

```csharp
internal sealed class ApproveExpenseCommandHandler
    : ICommandHandler<ApproveExpenseCommand, ApproveExpenseCommandResult>
{
    private readonly IExpenseRepository _expenseRepository;

    public ApproveExpenseCommandHandler(IExpenseRepository expenseRepository)
    {
        _expenseRepository = expenseRepository;
    }

    public async Task<ApproveExpenseCommandResult> HandleAsync(ApproveExpenseCommand command, CancellationToken cancellationToken)
    {
        var expense = await _expenseRepository.GetByIdAsync(command.ExpenseId, cancellationToken);
        expense.Approve(command.ApproverId, command.HandledAt);
        _expenseRepository.Store(expense);
        return new ApproveExpenseCommandResult(expense.Id);
    }
}
```

A use case whose record declares `consistency: atomic` over several aggregates is the one exception: the handler loads, calls, and stages each aggregate its `writes` names, one method each.

**Checked by:** `dotnet build` reports `LS2012` for a handler that throws a forbidden refusal or takes the authorization guard, `LS2013` for an audit call that reads the message, `LS2014` for a find followed by a create, `LS2015` for a store inside a loop, `LS2021` for a handler holding a command or event mediator, `LS2065` for a handler calling more than one act on one loaded root or branching on the root state, and `LS2067` for a commit called outside the single Platform post-handler.

### Enforce Handler Budgets, Read Boundaries, and Sync Parity

**ID:** `litespec/packs/dotnet/application#enforce-handler-budgets-read-boundaries-and-sync-parity`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler

**Statement:** A .NET handler MUST respect constructor and size budgets, query only through tenant-filtered read contexts without repositories or in-memory paging, keep command handlers free of `IReadDbContext` and `IQuerySession`, avoid `IServiceProvider` service locators, match declared `writes` and sync targets, and require `customHandler: true` on the use-case record for any hand-written handler companion, while `DomainException` throws with stable refusal codes stay allowed from handlers, validators, and generated context loaders.

**Rationale:** Handlers that bypass constructor budgets, pull in read contexts on the write path, locate services at run time, or page lists in memory move business rules and query boundaries out of Domain and persistence. Enforcing these limits at build and model-check time keeps handlers thin, prevents undeclared mutations, and keeps generated and hand-written handlers synchronized.

**Example:** The Claimwick list-expenses query handler projects directly through `IReadDbContext` with a tenant filter and store-level paging, while the submit-expense command handler uses its repository without `IReadDbContext` or `IServiceProvider`.

**Checked by:** `dotnet build` reports `LS2011` for a query handler taking a repository, `LS2043` for exceeding the constructor dependency budget, `LS2063` for a tenant-scoped query omitting a tenant filter, `LS2074` for exceeding the handler size budget, `LS2076` for an Application service locator or imperative leak, and `LS2077` for a command handler using a read context or a list query paging in memory; `litespec check` reports `write-undeclared`, `handler-size-limit` (level S), and `helper-duplicate` (level S), and `litespec check --review` reports `sync-suppressed` (level S).

### Call Shared Logic Instead of Copying It

**ID:** `litespec/packs/dotnet/application#call-shared-logic-instead-of-copying-it`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, reaction, job

**Statement:** A command handler, query handler, event handler, or job MUST call shared logic from its one home, the aggregate, a domain service, or the rulebook model, instead of carrying a copy of another slice's method body.

**Rationale:** A handler body has three steps: the load, the one domain call, and the stage. A rule, calculation, or projection copied into the handler adds a fourth step that no record owns and no other slice shares, so each fix lands in every copy or misses one. Calling the aggregate method, the domain service, or the rulebook model keeps the handler at its three steps and the logic behind one call. This provision binds `litespec/core/domain-model#keep-one-home-for-each-rule-calculation-and-projection` for .NET.

**Example:** Claimwick submit-expense handler calls `Expense.Submit` with the receipt threshold it loaded, and the approve-expense handler calls `expense.Approve`: each handler holds its three steps while the expense aggregate holds the rules. A per-diem walk copied into both handlers would report `logic-duplicate`; both call the travel rulebook model instead.

**Checked by:** `litespec check` reports `logic-duplicate` (level S) for one method or local-function body of at least 6 statements or 80 tokens carried in two or more different folders.

### Dispatch Declared Effects Through Their Entry Points

**ID:** `litespec/packs/dotnet/application#dispatch-declared-effects-through-their-entry-points`

**Strength:** required

**Applies to:** artifact: reaction, job

**Statement:** An event handler or job MUST dispatch each declared `sends` effect through the messenger port, each declared `calls` effect through its external-system port, its one declared `runs` effect through `ICommandMediator`, and each declared `commands` edge through `ICommandMediator`, after the commit that stored the fact it answers, while the pipeline stages each raised domain event, each module event translating it, and each outbound integration event translating it in the same commit.

**Rationale:** A command handler changes its aggregate and returns; it dispatches nothing. The aggregate raises its facts, and the outbox stages them in the same commit through `outbox.StageCollectedEvents()`. The same commit stages each module event and each outbound integration event whose record translates a raised domain event, with the platform collecting each one beside its domain event. Each is built by its static `From` method from that domain event alone, so no module code publishes. After that commit, an event handler answers each fact through its entry point, sending each command in its own pipeline and commit. Each handler gets its own delivery under [Outbox](../../core/outbox.md), so one failing handler retries alone. This provision binds `litespec/core/backend-application#dispatch-only-declared-effect-edges` for .NET.

**Example:**

```csharp
// The commit step stores the changed aggregate and stages the facts it raised in one transaction.
outbox.StageCollectedEvents();

// Claimwick.Spending.Contracts/Expenses/Events/ExpenseReimbursedModuleEvent.generated.cs: built from its domain event alone.
public sealed class ExpenseReimbursedModuleEvent
{
    public ExpenseReimbursedModuleEvent(ExpenseId expenseId, EmployeeId employeeId, Money amount, DateTimeOffset reimbursedAt)
    {
        ExpenseId = expenseId;
        EmployeeId = employeeId;
        Amount = amount;
        ReimbursedAt = reimbursedAt;
    }

    public ExpenseId ExpenseId { get; init; }

    public EmployeeId EmployeeId { get; init; }

    public Money Amount { get; init; }

    public DateTimeOffset ReimbursedAt { get; init; }

    public static ExpenseReimbursedModuleEvent From(ExpenseReimbursedDomainEvent fact) =>
        new(fact.ExpenseId, fact.EmployeeId, fact.Amount, fact.ReimbursedAt);
}
```

**Checked by:** `litespec check` reports `effect-undeclared` for a dispatch no record declares, and `dotnet build` reports `LS2021` for a command or event mediator held outside an endpoint, event handler or job and `LS2022` for an event published outside the platform.

### Subscribe Each Reaction Handler to Its Declared Triggers

**ID:** `litespec/packs/dotnet/application#subscribe-each-reaction-handler-to-its-declared-triggers`

**Strength:** required

**Applies to:** artifact: reaction

**Statement:** The event handlers marked with a reaction MUST together subscribe to exactly the events the reaction names in `triggeredBy`.

**Rationale:** The reaction record states the facts its handlers answer, and each handler subscribes by implementing its event-handler interface for one event type. A handler subscribed to an event the record omits answers a fact nobody reviewed, while a named trigger with no subscribed handler is a promise the code does not keep. The check resolves each subscribed type through the event own mark, so the mark on the event class is the link the reader follows. This provision binds [Backend Application](../../core/backend-application.md) for .NET, where the subscription is the event type of the handler event-handler interface.

**Example:** Claimwick reaction `reaction/spending.send-approver-reminders-on-expense-submitted` names `domain-event/expense.submitted` in `triggeredBy`: `SendApproverRemindersOnExpenseSubmittedEventHandler` implements `IEventHandler<ExpenseSubmittedDomainEvent>`, and `ExpenseSubmittedDomainEvent` carries the mark `domain-event/expense.submitted`.

**Checked by:** `litespec check` reports `reaction-subscription-drift` (level S) for a marked handler subscribed to an event outside its reaction's `triggeredBy`, and `reaction-trigger-unhandled` (level S) for a declared trigger with no marked handler subscribed to it.

### Bind the Pipeline to the Pinned LiteBus APIs

**ID:** `litespec/packs/dotnet/application#bind-the-pipeline-to-the-pinned-litebus-apis`

**Strength:** required

**Applies to:** artifact: any

**Statement:** An Application MUST compose its command pipeline through the selected persistence provider's pinned LiteBus APIs for commit, authorization, audit, idempotency, fault classification, delivery, event staging, immediate dispatch, and the timestamp.

**Rationale:** One pinned binding per provider and position keeps every project pipeline identical. A Marten project commits through `commands.UseMartenUnitOfWork()`, registered at `HandlerPriorities.UnitOfWork`, so the pipeline commits once. An EF Core project commits the scoped `DbContext` through the manifest-pinned EF Core storage APIs and uses the same declaration classes. Authorization emits 1-argument `AuthorizationDeclaration.Authorized(string)` matching LiteBus `8.3.0` through `AccessPolicies` (`Permission`, `RecentSignIn`, `SelfPermission`, `RecentSignInSelf`, `When` for `access.condition`, `SystemOr` for `runsAs: system`, `AnyPermission`, and `InTenant`), reading `accessPoliciesNamespace` (default `<Root>.Platform.Access`). The project answers `AuthorizeAsync(policy, message, cancellationToken)` for the declared policy.

Per-slice context loaders are strictly optional and run only in two cases: a snapshot shared across two or more pipeline stages (authorization and handler stages), or a complex multi-aggregate or cross-module snapshot that keeps a command handler focused on its write transition. In those cases a sealed generated `{UseCase}ContextLoader.generated.cs` implementing `IMessageContextLoader<TMessage, TContext>` runs strictly after holds and parsing, exposing `IMessageContext<TContext>` to the handler while staying read-only, inside its single use-case folder (`Application/UseCases/{Segment}/{Stem}/`). Ordinary single-aggregate commands and queries carry no boilerplate context pair to move reads out of the handler; the handler injects repositories or readers directly instead. Legacy `Application/Contexts/` folders are retired and forbidden (`code-placement-drift`). Enriched read-model projections implement `IEnrichedProjection`, and recurring job batch selection uses `IRecurringCommandBatchSource<TCommand>`.

Audit runs through `AuditDeclaration.Audited(...).WithTargetFrom<TCommand>(...).WithReasonFrom<TCommand>(...)` or `AuditedDeclaration.WithTargetFromResult<TMessage, TResult>(...)` in the message `{Message}AuditDefinition` from `LiteBus.Messaging.Abstractions.Auditing`, with `IAuditDefinition<T>` and `IAuditTargetDefinition<T>` kept separate so a hand-written target never suppresses `IAuditDefinition<T>`. A Marten project runs the chain through `AddAuditing(auditing => auditing.UseMartenStore().UseHashChain(chain => ...))`, writing its records in the Marten session of the business unit of work. A SQLite project uses the pinned SQLite audit store and its append-only triggers. In both providers, a captured success record commits or rolls back with the change.

`StoreAs<TDocument, TMapper>()` names the stored document and its `IAuditRecordMapper<TDocument>`, with `SegmentBy`, `SignCheckpointsWith`, `CheckpointWhen`, `PublishCheckpointsTo`, and `VerifyAgainst` filling the remaining positions, and the Marten store registers its `IAuditCanonicalizer<TDocument>` as a replaceable default.

Idempotency runs through `{Message}IdempotencyDefinition`, declaring mode `key` via `IdempotencyDeclaration.KeyedBy<T>(...)` with `{ ReplayResult = true }` for `replay: returns-first-result`, or `IdempotencyDeclaration.Exempt(rationale)` for `state` or `none`. A keyed message declares `idempotency.releaseWhen` (a list of result boolean properties) to emit `.ReleaseClaimWhen<TResult>(...)`, and a handler may call `IExecutionContext.ReleaseIdempotencyClaim()`.

The system identity for a nested run is `ExecutionIdentity.System with { TenantId = ... }`. The pinned LiteBus floor is `8.3.0` or later, and `dotnet build` reports `LB1032` through `LB1035` for lowered, malformed, or out-of-stage declarations (including result audit selectors) and `LS2071` for a tenantless system identity dispatching a tenant-required message. Fault classification maps each provider's constraint and concurrency faults to its refusal: a Marten project uses `UseFaultRefusalClassifierInstance(new PostgreSqlConstraintRefusalClassifier(map))`, a `sqlite` with `efcore` project registers the classifier for its `DbUpdateException` and provider exception, and a `postgresql` with `efcore` project uses the generated `{Product}PostgreSqlEfCoreFaultRefusalClassifier`, which maps a `DbUpdateConcurrencyException` and a PostgreSQL `23505` unique violation by `ConstraintName` to the use case conflict refusal and lets every other database error propagate. Delivery runs through `outbox.EnablePerHandlerDelivery()`, reaching each handler separately.

Event staging runs through `outbox.StageCollectedEvents()`, draining the facts `IDomainEventCollector` holds into the same commit as the aggregate change. Harvesting moves the raised domain events into that collector: `outbox.HarvestDomainEvents(...)` on the outbox builder names the aggregate root base, and the Marten harvester registers on the storage builder through `postgres.UseDataSource(dataSource).UseMartenTransactionalOutbox().HarvestDomainEvents()`. An EF Core project uses the pinned EF Core or SQLite outbox storage and harvests the same collector inside its unit of work. Each domain event type takes one decision: `TranslateDomainEvent<TEvent>(...)` stages the module and integration events it translates, `IgnoreDomainEvent<TEvent>()` drops it, and `RequireDomainEventDecision()` fails staging before the commit when a harvested event has no decision. Each translation builds its module event by its static `From` method from the domain event alone.

In-process dispatch runs through `outbox.UseInProcessDispatch()` with `outbox.EnableOutboxProcessor()`, against the selected product database, with transport dispatchers toward the external system the record names in `through`. The WebApi host or a separate Worker host can run the processor. Immediate dispatch runs through `outbox.EnableImmediateDispatch(...)`, and the timestamp through `IExecutionContext.HandledAt`.

Each message declares its pipeline positions in definition classes in the optional `Definitions/` subfolder of its use case `Application/` folder: `{Message}AuthorizationDefinition`, `{Message}AuditDefinition`, `{Message}TenancyDefinition`, and `{Message}IdempotencyDefinition`, each in its own file and implementing exactly one typed definition interface (`IAuthorizationDefinition<T>`, `IAuditDefinition<T>`, `ITenancyDefinition<T>`, `IIdempotencyDefinition<T>`), with zero raw `IMessageDefinition<T>` definitions. LiteBus verifies at composition through `RequireDeclaration` that every message carries them, and the project declares authorization, audit, tenancy, and idempotency through definitions alone.

**Example:** A Marten project composes its pipeline as follows:

```csharp
commands.UseMartenUnitOfWork();
outbox.UsePostgreSqlStorage(postgres => postgres
    .UseDataSource(dataSource)
    .UseMartenTransactionalOutbox()
    .HarvestDomainEvents());
outbox.UseInProcessDispatch();
outbox.EnableOutboxProcessor();
outbox.EnablePerHandlerDelivery();
outbox.StageCollectedEvents();
```

An EF Core project keeps the same definition classes and pipeline order, and binds commit, audit, idempotency, outbox storage, and fault classification to its scoped `DbContext` and selected database provider.

Claimwick reimburse-expense command carries `ReimburseExpenseCommandAuthorizationDefinition`, `ReimburseExpenseCommandAuditDefinition`, `ReimburseExpenseCommandTenancyDefinition`, and `ReimburseExpenseCommandIdempotencyDefinition` in the `Definitions/` subfolder of its use case folder, each implementing its one definition interface.

**Reviewed for:** Does every pipeline position use its pinned LiteBus API? Check the command pipeline composition.

### Pass Explicit Mediation Settings to Nested Use Cases

**ID:** `litespec/packs/dotnet/application#pass-explicit-mediation-settings-to-nested-use-cases`

**Strength:** required

**Applies to:** artifact: reaction

**Statement:** An event handler that runs a nested use case MUST pass explicit mediation settings carrying the identity the nested use case runs as.

**Rationale:** A nested command sent with ambient settings runs as whoever the outer pipeline authorized, or as no identity at all. The nested use case then passes an access check meant for another caller or fails one it was meant to pass. Explicit mediation settings state the identity on the send, so the nested pipeline authorizes the identity the handler names.

**Example:** In the library product, the handler that answers `domain-event/loan.loan-borrowed` runs the mark-book-lent use case with explicit settings carrying the system identity:

```csharp
await _commandMediator.SendAsync(
    new MarkBookLentCommand(@event.BookId, @event.LoanId),
    mediationSettings,
    cancellationToken);
```

The settings carry the identity the nested command runs as, so its access check authorizes that identity.

**Checked by:** `dotnet build` reports `LS2034` for an event handler running a nested use case without explicit mediation settings.

### Keep Nested Types in Inputs, Outputs, and Definitions Folders

**ID:** `litespec/packs/dotnet/application#keep-nested-types-in-models-and-definitions-folders`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** A use case MUST keep only sealed generated files and their allowed hand-written companions at its root: `{Message}Handler.generated.cs` plus `{Message}Handler.cs` only when the record sets `customHandler: true`, `{Message}Validator.generated.cs` plus optional `{Message}Validator.cs` cross-field pair, strictly optional `{UseCase}Context.generated.cs` and `{UseCase}ContextLoader.generated.cs` only for a snapshot shared across two or more pipeline stages or a complex multi-aggregate or cross-module snapshot, never as boilerplate for an ordinary single-aggregate use case, and optional `*Mappings.cs` and `*Parser.cs`, placing its top-level message and input sub-types in `Inputs/`, its top-level result and output sub-types in `Outputs/`, and its pipeline definitions (including the hold definition) in `Definitions/` as standalone top-level `sealed class` pure data types with explicit constructors and `{ get; init; }` properties, with one top-level type per file, zero nested types, and each subfolder created only when it holds a part.

**Rationale:** A nested type hides a type the reviewer never opens: the message file grows while the sub-type answers to no record of its own. One file per type puts each sub-type where the use-case layout says it lives, and the `.Inputs`, `.Outputs`, and `.Definitions` namespaces mirror the folders holding them. The closed set of part subfolders keeps every use-case folder shaped alike, so a reviewer finds the definitions and the sub-types in the same place each time. The top-level message and result live with their parts so each `Inputs/` and `Outputs/` folder shows the complete input and output contract of its use case.

The `{UseCase}Context` and `{UseCase}ContextLoader` pair is strictly optional, reserved for a snapshot shared across two or more pipeline stages or a complex multi-aggregate or cross-module snapshot that keeps the handler on its write transition. An ordinary single-aggregate use case carries no pair and its handler injects repositories or readers directly. Any justified pair lives in its single use-case folder (`Application/UseCases/{Segment}/{Stem}/`), and a legacy shared `Application/Contexts/` folder is retired and forbidden (`code-placement-drift`).

**Example:** Claimwick list-expenses keeps its result item as one file in its `Outputs/` subfolder, and reimburse-expense keeps its four pipeline definitions as one file each in its `Definitions/` subfolder:

```text
Application/UseCases/Expenses/ListExpenses/Outputs/ListExpensesQueryResultItem.cs
Application/UseCases/Expenses/ReimburseExpense/Definitions/ReimburseExpenseCommandIdempotencyDefinition.cs
```

The result item declares namespace `Claimwick.Spending.Application.UseCases.Expenses.ListExpenses.Outputs`, and each definition declares the matching `.Definitions` namespace.

**Checked by:** `dotnet build` reports `LS3009` for a pure data type under `Inputs/` or `Outputs/`, whether a `sealed class` or a record, that declares behavior or injects services, since a message part is a pure data type and never a service, and `LS5017` for a type in Application without a recognized role suffix or exempt folder.

### Declare Each Pipeline Position Beside Its Message

**ID:** `litespec/packs/dotnet/application#declare-each-pipeline-position-beside-its-message`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** Each message MUST declare its authorization, audit, tenancy, and idempotency positions in `{Message}AuthorizationDefinition`, `{Message}AuditDefinition`, `{Message}TenancyDefinition`, and `{Message}IdempotencyDefinition` classes beside the message, each implementing its one typed sugar interface and never a raw `IMessageDefinition<T>`.

**Rationale:** One typed interface per position keeps every project pipeline identical: the authorization guard reads the policy decision, the audit chain records the target and reason, and idempotency keys or exempts the repeat. A raw message definition bypasses the position LiteBus verifies at composition, so a message carrying one answers to a contract no check holds.

**Example:** The library rename-book command repeats to the same state, so its idempotency definition exempts it with its rationale:

```csharp
internal sealed class RenameBookCommandIdempotencyDefinition : IIdempotencyDefinition<RenameBookCommand>
{
    public IdempotencyDeclaration Idempotency =>
        IdempotencyDeclaration.Exempt("Renaming to the same title twice leaves the same state.");
}
```

**Reviewed for:** Does every message carry its authorization, audit, tenancy, and idempotency definitions beside it, each on its typed interface with no raw message definition? Look at each use-case `Application/Definitions/` folder beside its message.

### Declare Each Hold Beside Its Guarded Command

**ID:** `litespec/packs/dotnet/application#declare-each-hold-beside-its-guarded-command`

**Strength:** required

**Applies to:** artifact: command-handler; when: concurrency

**Statement:** A command whose record declares cross-aggregate guards MUST carry its `{Message}HoldDefinition` class in the `Definitions/` subfolder of its use case folder, naming the shared state the command guards and the patience the pipeline waits before the wait ends as a conflict.

**Rationale:** A guard with no definition hides the coordination beside the handler: the handler takes a lock the record never names, with a key and a patience no review sees. One hold definition per guarded command names the guarded state and the patience in the folder the use-case layout fixes, so the pipeline takes the hold after validation and releases it on completion. This provision binds `litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage` for .NET, where the guarded wait is pipeline work.

**Example:** The Claimwick close-period command carries `ClosePeriodCommandHoldDefinition` with an exclusive hold over the spending period, so two closes of the same period serialize instead of interleaving.

**Checked by:** `litespec check` reports `definition-missing` for a command declaring `consistency.guards` with no matching `{Message}HoldDefinition` in its use-case `Definitions/` folder, and `hold-key-drift` for a hold key that drifts from the declared hold specification.

### Inject the Execution Context Instead of Reading Ambient State

**ID:** `litespec/packs/dotnet/application#inject-the-execution-context-instead-of-reading-ambient-state`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler

**Statement:** A handler MUST take its timestamp and identity through the injected `IExecutionContext` or the command-carried `HandledAt`, never through a static ambient context.

**Rationale:** A static ambient call hides the dependency in the body: the handler reads a clock the test never sets and a caller never sees. The injected context fixes one moment per message, so every decision in one handling answers to the same time and the handler stamps without reading the system clock.

**Example:** The Claimwick approve-expense handler takes `IExecutionContext` through its constructor and stamps its approval with the handled timestamp instead of reading a static ambient context:

```csharp
public ApproveExpenseCommandHandler(IExpenseRepository expenseRepository, IExecutionContext executionContext)
{
    _expenseRepository = expenseRepository;
    _executionContext = executionContext;
}
```

**Checked by:** `dotnet build` reports `LS2044` for a read of `AmbientExecutionContext.Current` in Application or WebApi and `LS2036` for an ambient clock read outside composition: a `Now`, `UtcNow`, or `Today` property of `DateTime` or `DateTimeOffset`, or a `TimeProvider.System` read.

### Write Validators Only for Messages with Structural Rules

**ID:** `litespec/packs/dotnet/application#write-validators-only-for-messages-with-structural-rules`

**Strength:** required

**Applies to:** artifact: validator

**Statement:** A `{UseCase}CommandValidator` or query validator MUST exist only for a message whose input has structural rules.

**Rationale:** An empty validator suggests checks that never run: the reader opens the file and finds no rule, while the pipeline runs a step that judges nothing. Structural problems fail fast in the validator before Domain loads anything, while state refusals need the loaded aggregate and surface as Domain refusals. A message with no structural rules carries no validator file, so each validator on disk answers to input its message states.

**Example:** The Claimwick approve-expense validator rejects an empty expense identifier, while the library current-opening-hours query, which takes no input, carries no validator.

**Checked by:** `dotnet build` reports `LS2064` for a validator holding a repository, write session, mediator, rulebook, or port, and for a validator that declares no validation rules.

### Parse Raw Input with a Pure Message Parser

**ID:** `litespec/packs/dotnet/application#parse-raw-input-with-a-pure-message-parser`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler

**Statement:** A use case that parses raw primitives into Domain values MUST carry a `{Message}Parser` beside its handler implementing `ICommandParser<TCommand, TParsed>` or `IQueryParser<TQuery, TParsed>` with the parsed shape in the standalone top-level `sealed class` pure data type `Parsed{UseCase}` carrying `<implements>{useCaseId}#parsed</implements>`, owning all raw primitive conversion so the handler reads `IParsedMessage<TParsed>` without re-parsing raw text, keeping the parser free of repositories, read contexts, mediators, rulebooks, and ports with no invariant decisions, and a message carrying only typed values or primitives that need no conversion carries no parser.

**Rationale:** Raw strings, page tokens, and filter text are structural concerns: owning their conversion completely in `ICommandParser<TCommand, TParsed>` or `IQueryParser<TQuery, TParsed>` keeps handlers reading typed `IParsedMessage<TParsed>` values instead of re-parsing raw text. A parser that reads a store or calls a port judges state the record left to Domain, and a parsing rule copied per caller drifts the way a copied domain rule does.

**Example:** The Claimwick list-expenses query carries `ListExpensesQueryParser` turning the raw page token and filter text into the parsed cursor and filter values, and the handler pages the store with the parsed cursor:

```csharp
internal sealed class ListExpensesQueryParser
    : IQueryParser<ListExpensesQuery, ParsedListExpenses>
{
    public ParsedListExpenses Parse(ListExpensesQuery query) =>
        new(ExpenseCursor.Parse(query.PageToken), ExpenseFilters.Parse(query.FilterText));
}
```

**Checked by:** `dotnet build` reports `LS2050` for a parser that names a repository, read context, mediator, rulebook, or port.

### Map Inbound Inputs and Outbound Results with a Pure Use Case Mapping

**ID:** `litespec/packs/dotnet/application#project-non-trivial-results-with-a-pure-use-case-mapping`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler

**Statement:** A use case with non-trivial inbound command-to-domain-input mapping or outbound result projection MUST carry a `{UseCase}Mappings` class beside its handler, staying strictly synchronous with zero task returns, zero repository, session, or mediator parameters, zero Domain refusal throws, zero file rendering (such as XML, CSV, or JS generation), and zero filtering or aggregation, while keeping simple one-line constructions inline in the handler.

**Rationale:** Long mapping blocks inside the handler bury load, call, and stage steps under shape translation. Keeping `{UseCase}Mappings` strictly synchronous, pure, and free of throws, rendering, filtering, or aggregation keeps presentation and format work behind ports and Domain rules inside Domain.

**Example:** The Claimwick list-expenses query carries `ListExpensesMappings` turning each stored row into its result item, and the submit-expense command carries `SubmitExpenseMappings` turning inbound line inputs into Domain value inputs, leaving handlers at their three steps.

**Checked by:** `dotnet build` reports `LS2049` for a `{UseCase}Mappings` class that declares a task return, takes a repository, session, or mediator parameter, renders formats, filters or aggregates collections, or throws a Domain exception, `LS2075` for a handler building a large inline mapping, and `LS2076` for an `InvalidOperationException` throw from a handler or mapping.

### Stage Aggregates Through Single-Capability Repository Verbs

**ID:** `litespec/packs/dotnet/application#stage-aggregates-through-single-capability-repository-verbs`

**Strength:** required

**Applies to:** artifact: command-handler

**Statement:** A handler MUST load through throwing `GetByIdAsync`, read absence-normal rows through nullable `FindBy...Async`, stage through `void Store` and `void Remove`, and erase tenant scope through `EraseWorkspaceAsync`, keeping reporting projections in the top-level `ReadModels/` and non-aggregate work behind dedicated ports.

**Rationale:** One verb per job keeps every repository shaped alike: the throwing load serves commands continuing past the read, the nullable find serves lookups where absence is normal, and the void stage marks the unit of work without async ceremony. Reporting queries and file stores leave aggregate repositories, so the aggregate surface holds one capability. Identifiers on every verb are typed ID structs, and caller-caused failures surface as validator findings or Domain refusals instead of raw invalid-operation throws.

**Example:** The Claimwick expense repository throws its not-found refusal from `GetByIdAsync` and stages through `void Store`:

```csharp
internal interface IExpenseRepository
{
    Task<Expense> GetByIdAsync(ExpenseId id, CancellationToken cancellationToken);
    void Store(Expense expense);
    void Remove(Expense expense);
}
```

**Reviewed for:** Does every aggregate repository expose only the five verbs with typed identifiers, with reporting and non-aggregate work elsewhere? Look at each repository interface beside its aggregate.

## Conventions

None.