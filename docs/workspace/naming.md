# Naming and Code Style

**Stack:** any
**Concern:** workspace

This page defines how code gets named in a LiteSpec codebase: a fixed suffix per architectural role, the aggregate root name at the start of each type an aggregate owns, and one casing map for frontend files. A name states the business intent and architectural role without opening the file. The rules apply to anyone who names code, and especially to agents working across sessions.

## Concepts

### Anchored Names

An aggregate root is the single type through which outside code changes an aggregate. Each type the aggregate owns starts its qualified name with the full name of the root, so the name reveals its owner without folder context. `PostPublishedDomainEvent` and `PostState.Published` both lead with `Post`, while a namespace-level `PublishedState` leaves the owner out.

A type nested inside a declaring type inherits the prefix of that type through its qualified name. `PostState.Published` satisfies the shape, while a flat `PostStatePublishedState` repeats the anchor twice. The shape covers events, states, child entities, values, and discriminated unions.

### Role Suffixes

Each architectural role carries a fixed suffix: a command handler ends in `CommandHandler`, a result part carries its result full name, and an endpoint ends in `Endpoint`. The Role Suffixes table lists each role with its pattern and one example:

| Role | Pattern | Example |
|:---|:---|:---|
| Command message | `{UseCase}Command` | `CreateDraftCommand` |
| Command result | `{UseCase}CommandResult` | `CreateDraftCommandResult` |
| Command handler | `{UseCase}CommandHandler` | `CreateDraftCommandHandler` |
| Command validator | `{UseCase}CommandValidator` | `CreateDraftCommandValidator` |
| Query message | `{UseCase}Query` | `GetPostQuery` |
| Query result | `{UseCase}QueryResult` | `GetPostQueryResult` |
| Query result part | `{UseCase}QueryResult{Part}` | `ListPostsQueryResultItem` |
| Command result part | `{UseCase}CommandResult{Part}` | `SubmitExpenseCommandResultLine` |
| Query handler | `{UseCase}QueryHandler` | `GetPostQueryHandler` |
| Query validator | `{UseCase}QueryValidator` | `GetPostQueryValidator` |
| Aggregate state base | `{Aggregate}State` | `PostState` |
| Aggregate state case, flat | `{Aggregate}{State}State` | `PostPublishedState` |
| Aggregate state case, nested | `{Aggregate}State.{State}` | `PostState.Published` |
| Domain event | `{Aggregate}{PastFact}DomainEvent` | `PostPublishedDomainEvent` |
| Module event | `{Aggregate}{Fact}ModuleEvent` | `ExpenseReimbursedModuleEvent` |
| Integration event | `{Fact}IntegrationEvent` | `ExpenseSubmittedIntegrationEvent` |
| Event handler | `{Action}On{Fact}EventHandler` | `NotifySubscribersOnPostPublishedEventHandler` |
| Read model projection | `{ReadModel}On{Fact}Projection` | `ReimbursedExpenseOnExpenseReimbursedProjection` |
| Repository implementation | `{Aggregate}Repository` | `PostRepository` |
| Endpoint | `{UseCase}Endpoint` | `CreateDraftEndpoint` |
| HTTP request | `{UseCase}Request` | `CreateDraftRequest` |
| HTTP response | `{UseCase}Response` | `CreateDraftResponse` |
| HTTP response part | `{UseCase}Response{Part}` | `ListPostsResponseItem` |
| HTTP pagination model | `PaginationModel` | `PaginationModel` |
| Polymorphic transport model base | `{Concept}Model` | `FulfillmentOutcomeModel` |
| Polymorphic transport model case | `{Case}{Concept}Model` | `ShippedFulfillmentOutcomeModel` |
| Persistence configuration | `{PersistedType}Configuration` | `PostConfiguration` |
| Registration class | `{Layer}ServiceRegistration` | `InfrastructureServiceRegistration` |

Full suffixes keep coordination apart from projection, and boundary data apart from business objects. The top folder states the layer of the file, and inside a layer folder the suffix states its role: a type whose name ends in `Endpoint`, `Request`, or `Response` is a WebApi file, and one ending in `Command`, `Query`, `Result`, `Handler`, or `Validator` is an Application file.

### Test Role Suffixes

Each test role carries a fixed suffix and a fixed folder. The folder states which plane the test proves, and the suffix states that role in the type name. This table owns suffix patterns only: test project names, closed folder sets, and library stacks live on the stack testing page for the stack in use, such as the [.NET Testing](../packs/dotnet/testing.md) page. The table lists each role with its folder, pattern, and one example:

| Role | Folder | Pattern | Example |
|:---|:---|:---|:---|
| Domain use-case tests | `{Module}/{Aggregates}/{UseCase}/` | `{UseCase}DomainTests` | `SubmitExpenseDomainTests` |
| Domain calculation examples | `{Module}/{Aggregates}/{UseCase}/` | `{UseCase}CalculationExamplesTests` | `CalculatePerDiemCalculationExamplesTests` |
| Aggregate state transitions | `{Module}/{Aggregates}/` | `{Aggregate}TransitionsTests` | `ExpenseTransitionsTests` |
| Domain rule tests | `{Module}/{Aggregates}/Rules/` or `{Module}/Rules/` | `{Rule}RuleTests` | `ReceiptThresholdRuleTests` |
| Kernel or rulebook tests | `Kernel/{Group}/` or `{Jurisdiction}/` | `{Concept}DomainTests` | `MoneyDomainTests` |
| Use-case integration scenarios | `{Module}/{Aggregates}/{UseCase}/` | `{UseCase}ScenarioTests` | `ApproveExpenseScenarioTests` |
| Use-case pipeline proofs | `{Module}/{Aggregates}/{UseCase}/` | `{UseCase}PipelineTests` | `ApproveExpensePipelineTests` |
| Reaction tests | `{Module}/Reactions/On{Fact}/` | `{Action}On{Fact}ReactionTests` | `SchedulePayoutOnExpenseApprovedReactionTests` |
| Job tests | `{Module}/Jobs/{Job}/` | `{Job}JobTests` | `ExpirePendingApprovalsJobTests` |
| Process or saga tests | `{Module}/Processes/{Process}/` | `{Process}ProcessTests` | `ExpenseReimbursementProcessTests` |
| Cross-module seam contract | `Seams/{Producer}To{Consumer}/` | `{Event}SeamContractTests` | `ExpenseApprovedSeamContractTests` |
| External adapter tests | `{Module}/Adapters/{ExternalSystem}/` | `{ExternalSystem}AdapterTests` | `PayoutGatewayAdapterTests` |
| Single-use-case HTTP contract | `{Module}/{Aggregates}/{UseCase}/` | `{UseCase}HttpTests` | `SubmitExpenseHttpTests` |
| Multi-step HTTP flow | `Flows/{Flow}/` | `{Flow}FlowFeatureTests` | `SubmitAndApproveExpenseFlowFeatureTests` |
| HTTP security contract | `Security/` | `{Topic}HttpTests` | `AuthorizationMatrixHttpTests` |
| HTTP or MCP surface contract | `Surface/` | `{Topic}HttpTests` | `ProblemDetailsHttpTests` |
| Schema parity plumbing | `Plumbing/` | `{Topic}ParityTests` | `MigrationSchemaParityTests` |
| Concurrency plumbing | `Plumbing/` | `{Topic}ConcurrencyTests` | `PersistenceConcurrencyTests` |
| Host or persistence plumbing | `Plumbing/` | `{Topic}PlumbingTests` | `TenantIsolationPlumbingTests` |
| Architecture rules | Project root | `{Topic}ArchitectureTests` | `LayerBoundaryArchitectureTests` |
| Withheld money-risk runner | `{Withheld}/{Module}/` | `{Aggregate}WithheldTests` or `{Module}WithheldTests` | `ExpenseWithheldTests` |

### Test Support Suffixes

Each test support type carries the suffix its role assigns and holds zero `[Fact]` or `[Theory]` methods. Support code provides hosting, building, driving, and fault injection for the tests that use it, and a support type that proves behavior belongs in the test role tables instead. The closed table lists each support role with its folder, pattern, and one example:

| Role | Folder | Pattern | Example |
|:---|:---|:---|:---|
| Assembly-wide fixture | `Support/Host/` | `{Product}TestAssemblyFixture` | `ClaimwickTestAssemblyFixture` |
| Class-level integration fixture | `Support/Host/` | `{Product}ApplicationFixture` | `ClaimwickApplicationFixture` |
| Template database manager | `Support/Host/` | `{Product}TemplateDatabase` | `ClaimwickTemplateDatabase` |
| ASP.NET Core test host | `Support/Host/` | `{Product}WebAppFactory` | `ClaimwickWebAppFactory` |
| xUnit collection definition | `Support/Host/` | `{Topic}Collection` | `ExpensesHttpCollection` |
| Outbox harness implementation | `Support/Outbox/` | `{Product}OutboxTestHarness` | `ClaimwickOutboxTestHarness` |
| Scenario entry wrapper | `Support/Outbox/` | `{Product}Scenario` | `ClaimwickScenario` |
| Clock or harness extensions | `Support/Outbox/` | `{Subject}Extensions` | `FakeTimeProviderExtensions` |
| External port stub | `Support/Ports/` | `{ExternalSystem}PortStub` | `IdentityProviderPortStub` |
| Fault injection decorator | `Support/Ports/` | `{Aspect}Faults` | `CommandDispatchFaults` |
| Integration world builder | Lowest common `Support/` | `{Scope}WorldBuilder` | `ExpenseWorldBuilder` |
| Pure domain test data factory | Lowest common `Support/` | `{Aggregate}TestData` | `ExpenseTestData` |
| Typed HTTP test driver | `Support/Drivers/` | `{Module}HttpDriver` | `ExpensesHttpDriver` |
| Withheld YAML loader or spec model | `Support/` | `WithheldYamlLoader`, `WithheldCaseSpec` | `WithheldYamlLoader` |

Batch sharding artifacts (`Part1`, `CoreScenario`, `EntriesA`, `Batch1`, `Slice1`, `Wave1`, `Temp`, `V2`, `Old`) and vague bucket names (`Helpers`, `Helper`, `Utils`, `Utility`, `Common`, `Shared`, `Misc`, `Other`, `General`, `Base`, `TestBase`, `Manager`, `Stuff`) are not used in test and support type names.

### Exceptions, Booleans, and Language Shape

An exception name states the rule that failed on which type. The Domain form puts both in the name: `{Root}{Refusal}DomainException`, ending in `DomainException` and starting with the aggregate root, as `ExpenseReceiptMissingDomainException` shows for the expense root.

A boolean answers a yes-or-no question, so its name asks one. The prefixes `Is`, `Has`, `Can`, or a precise verb make the question explicit: `HasLines` and `CanPublish` state a condition. A name fixed by an outside contract or an overridden member keeps its fixed wording.

Production code targets the pinned language version and uses its current construct over an older equivalent. In the dotnet stack that means collection expressions and pattern matching, which express the same intent with less incidental code. A generic name invites unrelated responsibility, because nothing in it excludes the next addition.

Vague bucket names stay out of class names where a narrower name exists, because a name that excludes nothing invites unrelated responsibility. The .NET stack page binds the exact banned list as a build error outside its kernel; this page states the naming reason only. `Factory` stays exact on a named static aggregate factory method in stacks that allow the method, so the ban covers the class and not the method where it applies.

### Frontend and Boundary Names

Each file gets one predictable name: kebab-case folders, PascalCase components with matching exports, and `use-{name}` hooks. One mapping lets you move between the documentation tree and the source tree without translation, and lets an agent derive the file from the feature name.

One business name per module spans Domain, Application, endpoints, features, and documentation. The Posts module maps to `Shop/Posts`, `features/posts`, and `.litespec/behavior/modules/posts` without translation. A second name in any layer reads as a second concept that exists nowhere.

A namespace starts with the product name and follows the folders beneath the project root. `src` and `apps` stay out, since they couple the type name to a workspace layout decision. The project root is the directory holding the project file, so each folder above it stays outside the namespace.

Route segments and JSON field names derive from the current aggregate or ubiquitous term, the shared Domain word for the concept. Renaming a Domain concept then renames its boundary names with it, so the contract and the language stay aligned. A project with client-facing names that predate its glossary records its own boundary naming in its project documentation.

## Standards

### Use Architectural Suffixes

**ID:** `litespec/workspace/naming#use-architectural-suffixes`

**Strength:** required

**Applies to:** artifact: state-record, domain-event, use-case, command-handler, query-handler, validator, reaction, repository, endpoint, job

**Statement:** An architectural type MUST carry the suffix its role assigns in the Role Suffixes table.

**Rationale:** A short name hides the role: `{UseCase}Handler` says nothing about coordination versus projection, and `{UseCase}Request` says nothing about passive boundary data. Full suffixes put the role in the name, so you sort types without opening files.

**Example:** An event handler names its act, the fact it answers, and the `EventHandler` suffix. `NotifySubscribersOnPostPublishedEventHandler` answers `PostPublishedDomainEvent` and sits in `Application/Reactions/OnPostPublished/`. The fact segment names the fact alone, so `NotifySubscribersOnPostPublishedDomainEventHandler` is wrong, while the event type keeps its `DomainEvent` suffix.

Application types keep their full suffix. The short forms `{UseCase}Result`, `{UseCase}Handler`, and `{UseCase}Validator` drop the command-or-query distinction the full name carries. A result part carries the full name of its result, not a bare summary name like `PostSummary`.

HTTP transport types keep their full use-case name too. `{UseCase}Request` and `{UseCase}Response` name the operation's boundary data, and each part in `Requests/` or `Responses/` leads with that name, such as `ListPostsResponseItem` for `ListPostsResponse`. A bare `Model` suffix marks a type as passive boundary data of no operation instead.

A polymorphic transport model mirrors a Domain discriminated union. Its abstract base names the concept and each sealed case names its case, with both ending in `Model`: `FulfillmentOutcomeModel` and `ShippedFulfillmentOutcomeModel`. The transport name drops the aggregate prefix of the Domain union, such as `OrderFulfillmentOutcome`, while its discriminator string keeps the stable case code of the Domain union unchanged.

**Checked by:** `dotnet build` reports `LS2061` for an architectural suffix type outside the folder its role assigns.

### Name Result Parts After Their Result

**ID:** `litespec/workspace/naming#name-result-parts-after-their-result`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** Each message, event, read-model, or transport part MUST lead with the full name of the owner it belongs to, as `{Owner}{Part}`: a use-case message or result part leads with `{UseCase}Command`, `{UseCase}CommandResult`, `{UseCase}Query`, or `{UseCase}QueryResult`; a domain, module, or integration event part leads with `{Aggregate}{Fact}DomainEvent`, `{Aggregate}{Fact}ModuleEvent`, or `{Aggregate}{Fact}IntegrationEvent`; a read-model part in `ReadModels/{Plural}/` leads with `{ReadModel}`; and a request, response, or tool part leads with `{UseCase}Request`, `{UseCase}Response`, `{UseCase}McpToolInput`, or `{UseCase}McpToolOutput`.

**Rationale:** A part named for its own shape instead of its owner collides with each other owner shaping the same thing: two summaries named `PostSummary` answer different queries with different fields. Leading with the full owner name keeps each part beside the owner it belongs to in each listing, and keeps command coordination apart from query projection without opening the file.

**Example:** `ListPostsQueryResultItem` belongs to `ListPostsQueryResult`, and `ReadLoanQueryResultHold` belongs to `ReadLoanQueryResult`. Both read beside their results in each listing. In Claimwick, the submit-expense request part `SubmitExpenseRequestLine` belongs to `SubmitExpenseRequest`, and the expense summary part `ExpenseSummaryLine` belongs to the `ExpenseSummary` read model.

**Checked by:** `dotnet build` reports `LS2009` for a part in an owner namespace or its `Inputs/`, `Outputs/`, `Requests/`, `Responses/`, or `Models/` child namespace whose name does not start with the owner name.

### Name Every Result After Its Use Case and Message Kind

**ID:** `litespec/workspace/naming#name-every-result-after-its-use-case-and-message-kind`

**Strength:** required

**Applies to:** artifact: use-case

**Statement:** Every result type MUST carry the name of its use case and message kind, as `{UseCase}CommandResult` for a command and `{UseCase}QueryResult` for a query.

**Rationale:** A short result name hides which use case it answers and whether that use case reads or writes: two use cases shaping the same thing each return a summary under one bare name, and each reader guesses. Carrying the full message name keeps each result beside the message it answers in every listing, and keeps command coordination apart from query projection without opening the file.

**Example:** `SubmitExpenseCommandResult` answers `SubmitExpenseCommand`, and `ListExpensesQueryResult` answers `ListExpensesQuery`. A result named `ExpenseSummary` answers neither on its face, so it is wrong.

**Checked by:** `dotnet build` reports `LS2042` for a command or query message whose result type is not named after the message.

### Place Each Trigger with What It Runs

**ID:** `litespec/workspace/naming#place-each-trigger-with-what-it-runs`

**Strength:** required

**Applies to:** artifact: reaction, job

**Statement:** Each event handler class MUST live in the `Application/Reactions/On{Fact}/` folder named for the fact it answers, and each job class in its `Application/Jobs/{Job}/` folder, with an event handler named `{Action}On{Fact}EventHandler`, and a handler whose record runs another module's use case stays in its own module, in the trigger folder its fact names.

**Rationale:** A reaction and a job are triggers, like an endpoint, and a trigger belongs to the fact or schedule that starts it. Placed in `Reactions/On{Fact}/`, the handler names the fact it answers, so the folder shows every answer to that fact in one listing. The question of what happens when a fact gets recorded gets answered by the model query on the event and by the handler names, which carry the fact.

**Example:** `Lending/Application/Reactions/OnLoanReturned/ExpireHoldOnLoanReturnedEventHandler` runs the expire-hold use case when a loan gets returned, and `Lending/Application/Reactions/OnLoanBorrowed/SendDueNoticeOnLoanBorrowedEventHandler` only sends the due notice. Both live in the `Reactions/` folder named for the fact they answer.

**Checked by:** `litespec model check` reports `code-placement-drift` (level S) for an event handler or job class outside the folder its record's effects name.

### Name Repository Variables After Their Interface

**ID:** `litespec/workspace/naming#name-repository-variables-after-their-interface`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, validator, reaction, repository, job

**Statement:** Each repository parameter, field or local MUST be named after its interface without the `I` prefix, ending in `Repository`.

**Rationale:** A short plural name hides which aggregate the variable guards. `orders` reads as a list, a query, or the repository, and each reader guesses. Naming the variable after its interface keeps one name per repository at each use site, so you read the dependency from the name alone.

**Example:** A parameter of type `IExpenseRepository` is named `expenseRepository`, and a field of type `ILoanRepository` is named `loanRepository`. Each use site then names the same dependency the same way.

**Reviewed for:** Does each repository parameter, field, or local carry the name of its interface without the `I` prefix? Read the repository use sites.

### Reveal Asynchrony and Cancellation in Operation Names

**ID:** `litespec/workspace/naming#reveal-asynchrony-and-cancellation-in-operation-names`

**Strength:** required

**Applies to:** artifact: command-handler, query-handler, validator, reaction, port, repository, endpoint, migration, job

**Statement:** An asynchronous operation MUST reveal its asynchrony in its name and accept cancellation explicitly when the operation is cancelable.

**Rationale:** A caller decides from the signature whether to await and what to cancel, so both answers belong in the signature: the name reveals the asynchrony and a cancelable operation accepts cancellation explicitly. An operation is cancelable when it performs I/O or awaits, and anything else has nothing to cancel.

**Checked by:** `dotnet build` reports `LS3001` for an asynchronous method whose name does not end in `Async`.

### Avoid Primary Constructors on Classes and Structs

**ID:** `litespec/workspace/naming#avoid-primary-constructors-on-classes-and-structs`

**Strength:** required

**Applies to:** artifact: aggregate, state-record, value-object, domain-event, use-case, command-handler, query-handler, validator, reaction, port, repository, endpoint, migration, job

**Statement:** A class or struct MUST NOT declare a primary constructor, except a positional record, which keeps its positional parameters for immutable data instead of captured state.

**Rationale:** A primary constructor parameter is captured, mutable, and visible in the whole class body. Nothing marks it read-only, so a method reassigns it and each later call sees the new value. Inside the body, the parameter name reads the same as a local, so you lose the cue that something is class state.

Copying a parameter into a property while using the parameter elsewhere stores it twice. Validation, guard clauses, and derived fields have no home: they need either field initializers with side effects or a second constructor that chains to the primary one. Documentation for the parameters moves to the type, where tools show it less well than on a constructor.

A type with several dependencies puts them all on the type line, which wraps badly and hides the type name and role. Positional records look the same but behave differently, with generated read-only properties, which misleads readers who know records. An explicit constructor with private read-only fields avoids each one of these.

**Example:**

```csharp
internal sealed class ApproveExpenseCommandHandler : ICommandHandler<ApproveExpenseCommand, ApproveExpenseCommandResult>
{
    private readonly IExpenseRepository _expenseRepository;

    public ApproveExpenseCommandHandler(IExpenseRepository expenseRepository)
    {
        _expenseRepository = expenseRepository;
    }
}
```

Positional records keep their positional form.

**Checked by:** `dotnet build` reports `LS3005` for a class or struct that declares a primary constructor.

## Conventions

None.
