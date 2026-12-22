# .NET Naming and Code Style

**Stack:** dotnet

**Concern:** workspace

This page states how C# code is named and styled in a .NET backend. It is for developers who name files, write handlers, and review C# diffs. A reader finds any type by its file, and one shared style keeps generated and hand-written code consistent. Names favor global unambiguity and mechanical predictability over brevity, as `litespec/core/agent#prefer-globally-unambiguous-names` states: every type under `Domain/<Plural>/` starts with its aggregate root, every domain service ends in `DomainService`, every refusal ends in `DomainException`, every port interface is named `I{Capability}{Role}.generated.cs` with `{Role}` from the closed singular ports suffix table, and every adapter ends in `Adapter`.

## Concepts

### Files and Style

A C# file carries the exact name of its primary type, so a reader and a tool find the type by the path. A generated file carries that name with the `.generated` segment before `.cs`, so `ApproveExpenseCommandHandler.generated.cs` holds `ApproveExpenseCommandHandler` and the stem before `.generated.cs` must match the primary type. Two top-level types in one file break that lookup and merge their histories in review. Only a small private or file-scoped nested type stays with its owner; anything bigger gets its own file under its own name. Use-case companion files take the message or use-case name with their role: parsers, parsed shapes, mappings, and hold definitions sit beside the message, and read-model files sit in `ReadModels/{Plural}/`.

A method taking a cancellation token places it last and names it `cancellationToken`. Callers then pass cancellation without reading the signature. File-scoped namespaces, braces on every body, explicit access modifiers, and sealed concrete classes keep diffs readable across every project.

### C# Role Names

The Role Suffixes table on the shared [Naming and Code Style](../../workspace/naming.md) page lists the suffixes for handlers, endpoints, reactions, and jobs. The table below adds the C#-specific names: the repository interface carries the `I` prefix, options classes carry the `Options` suffix, and each module project carries one entry type. Transport mapping classes use `ApiMappings` instead of the context-dependent `Mappings` suffix, while outbound result projections beside the handler use `{UseCase}Mappings`.

| Role | Pattern | Example |
|:---|:---|:---|
| Repository interface | `I{Aggregate}Repository` | `IPostRepository` |
| API mapping class | `{UseCase}ApiMappings` | `CreateDraftApiMappings` |
| Message parser | `{Message}Parser` | `ListExpensesQueryParser` |
| Parsed input | `Parsed{UseCase}` | `ParsedListExpenses` |
| Use-case mappings | `{UseCase}Mappings` | `ListExpensesMappings` |
| Hold definition | `{Message}HoldDefinition` | `ClosePeriodCommandHoldDefinition` |
| Use-case context | `{UseCase}Context.generated.cs` | `ApproveExpenseContext.generated.cs` |
| Use-case context loader | `{UseCase}ContextLoader.generated.cs` | `ApproveExpenseContextLoader.generated.cs` |
| MCP tool | `{UseCase}McpTool` | `ReimburseExpenseMcpTool` |
| MCP tool input | `{UseCase}McpToolInput` | `ReimburseExpenseMcpToolInput` |
| MCP tool output | `{UseCase}McpToolOutput` | `ReimburseExpenseMcpToolOutput` |
| Read-model document | `{ReadModel}` | `ReimbursedExpense` |
| Read-model key | `{ReadModel}Key` | `ReimbursedExpenseKey` |
| Read-model reader interface | `I{ReadModel}Reader` | `IReimbursedExpenseReader` |
| Read-model projection | `{ReadModel}On{Fact}Projection` | `ReimbursedExpenseOnExpenseReimbursedProjection` |
| Options class | `{ConfigurationPurpose}Options` | `EmailOptions` |
| Module entry type | `{Module}Module` | `SpendingModule` |
| Domain service | `{Concept}DomainService` | `CounterpartyMatchingDomainService` |
| Domain exception | `{Root}{Refusal}DomainException` | `ExpenseReceiptMissingDomainException` |
| Port interface | `I{Capability}{Role}.generated.cs` | `IMailSender.generated.cs` |
| Port exception | `{Port}{Reason}PortException` | `MailSenderQuotaPortException` |
| Adapter | `{Tech}{Port}Adapter` | `SmtpMailSenderAdapter` |
| Adapter exception | `{Port}{Reason}AdapterException` | `MailSenderTimeoutAdapterException` |
| Query string | `{UseCase}QueryString` | `ListExpensesQueryString` |
| Route | `{UseCase}Route` | `ReadExpenseRoute` |
| Process orchestrator | `{Process}ProcessOrchestrator.generated.cs` | `CloseCompanyDataProcessOrchestrator.generated.cs` |
| Process state | `{Process}ProcessState` | `WorkspaceErasureProcessState` |
| Reaction handler | `<Action>On{Fact}EventHandler` | `SendApproverRemindersOnExpenseSubmittedEventHandler` |

Every driven port lives in `Ports/{Port}/` as the single sealed generated interface `I{Port}.generated.cs` with all signature DTOs in `Ports/{Port}/Models/`, where `{Port}` is `{Capability}{Role}` and `{Role}` is exactly one closed singular suffix: `Gateway`, `Client`, `Store`, `Reader`, `Writer`, `Sender`, `Parser`, `Renderer`, `Scanner`, `Registry`, or `Provider`. A port name ending in `Port`, a bare noun with no role suffix, and a plural suffix such as `Readers` are forbidden, the folder name must equal the interface stem, and no concrete class or `AggregateRoot` parameter appears in `Ports/`. `dotnet build` reports `LS2061` for each breach. In Claimwick, `IMailSender.generated.cs` in `Ports/MailSender/` states a sender, while a bare `IMail` or a name ending in `Port` states no closed role and fails the check.

## Standards

### Match C# Files and Primary Types

**ID:** `litespec/packs/dotnet/naming#match-c-files-and-primary-types`

**Strength:** required

**Statement:** A C# file MUST contain one primary top-level type and take that type's exact name in `.cs` form, or in `.generated.cs` form for a generated file so the stem before `.generated.cs` equals the primary type name.

**Rationale:** A file named for its type lets a reader and a tool find the type by the path. Two top-level types in one file break that lookup and merge their histories in review. Only a small private or file-scoped nested type stays with its owner. The `.generated` segment marks generated code without hiding the type name, so `ExpenseApprovedDomainEvent.generated.cs` resolves to `ExpenseApprovedDomainEvent` by its stem alone.

**Checked by:** `dotnet build` reports `LS3003` for a hand-written C# file whose name differs from its primary type, and `litespec sync` self-check rejects a `.generated.cs` file whose stem differs from its primary type, declares multiple top-level types, or declares a nested type.

### Put the Cancellation Token Last

**ID:** `litespec/packs/dotnet/naming#put-the-cancellation-token-last`

**Strength:** required

**Statement:** In the dotnet stack, a method that takes a `CancellationToken` MUST place it last, or second to last before a `params` array, and name it `cancellationToken`.

**Rationale:** A token in a fixed trailing position lets every caller pass cancellation without reading the signature, and one name lets every reader tell the token from the data beside it. A token in the middle of a signature is passed in the wrong position, and a renamed token hides what it is at the call site.

**Example:** `SubmitExpenseCommandHandler.HandleAsync` takes `SubmitExpenseCommand` and then `CancellationToken cancellationToken`, so a caller passes the data first and cancellation last.

**Checked by:** `dotnet build` reports `LS3002` for a cancellation token that is misplaced or misnamed.

### Keep Implementation Style Consistent

**ID:** `litespec/packs/dotnet/naming#keep-implementation-style-consistent`

**Strength:** required

**Statement:** Production C# MUST use file-scoped namespaces, braces on every body, explicit access modifiers, and sealed concrete classes.

**Rationale:** File-scoped namespaces, braces on every body, explicit access modifiers, and sealed concrete classes change diff readability rather than behavior. One shared setting removes the debate from every review and keeps generated and hand-written code consistent.

**Checked by:** `dotnet build` reports `LS3004` for a concrete class with no derived type that is not sealed, `LS3006` for a member or record past its parameter budget, `LS3007` for a member past its nullable parameter budget, and `LS3008` for a member declaring more than one boolean parameter.

### Name Every Event Type by Its Kind

**ID:** `litespec/packs/dotnet/naming#name-every-event-type-by-its-kind`

**Strength:** required

**Statement:** An event type MUST end in the suffix of its kind: `{Root}{Fact}DomainEvent` for a domain event, `{Root}{Fact}ModuleEvent` for a module event, and `{Root}{Fact}IntegrationEvent` for an integration event, each starting with the aggregate root that raised it.

**Rationale:** A codebase holds all three kinds at once: the domain event an aggregate raises for its own module, the module event other modules consume, and the integration event leaving the product. A bare `Event` suffix, or no suffix, does not say which contract the type carries: whether the fact stays inside its module, is versioned for other modules, or has external consumers. The kind suffix puts that answer in the name, beside the `Command`, `Query`, `Result`, and `Id` suffixes the Role Suffixes table assigns, and the root prefix tells a reader which aggregate raised the fact without opening the file.

**Example:** In the Claimwick product, the expense aggregate raises `ExpenseApprovedDomainEvent` from `Domain/Expenses/Events/`, and the spending Contracts project publishes `ExpenseReimbursedModuleEvent` from `Contracts/Expenses/Events/` for the reporting module. A reaction keeps the fact with the handler suffix: `SendApproverRemindersOnExpenseSubmittedEventHandler` answers the submission.

**Checked by:** `dotnet build` reports `LS2031` for an event type whose name does not end in the suffix of its kind.

### Name Every Folder and Type for Its Reason

**ID:** `litespec/packs/dotnet/naming#name-every-folder-and-type-for-its-reason`

**Strength:** required

**Statement:** Outside the declared kernel named in `stackConfig.dotnet.kernel`, a folder or type MUST NOT carry any banned vague name: `Helper`, `Helpers`, `Manager`, `Util`, `Utils`, `Utility`, `Common`, `Shared`, `Misc`, `Coordinator`, `Engine`, `Facade`, `Wrapper`, `BaseService`, `DataService`, a production class outside the Kernel ending in `Factory`, a project or folder named `Providers`, or a type in `Domain/` ending in `Queries`.

**Rationale:** A folder named `Shared` or a type ending in `Manager` states no reason in its name, and each such name collects unrelated code. The declared kernel project is the one named exception, stated in one configuration key, so the exception stays visible instead of spreading.

**Example:** The declared kernel project passes; `Billing/Helpers/` and `OrderManager` outside it are reported, as are a `Providers/` project folder and an `ExpenseQueries` type in `Domain/`.

**Checked by:** `dotnet build` reports `LS3010` for any production class, interface, record, or folder outside the declared kernel carrying a banned vague name.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/packs/dotnet/naming#match-c-files-and-primary-types`, `litespec/packs/dotnet/naming#put-the-cancellation-token-last`, and `litespec/workspace/naming#use-architectural-suffixes`.

The namespace follows the folder path, as the shared [Naming and Code Style](../../workspace/naming.md) page describes.

```csharp
namespace Example.Posts.Application.CreateDraft;

internal sealed class CreateDraftCommandHandler
{
    private readonly IPostRepository _postRepository;
    private readonly IClock _clock;

    public CreateDraftCommandHandler(IPostRepository postRepository, IClock clock)
    {
        _postRepository = postRepository;
        _clock = clock;
    }

    public async Task<CreateDraftCommandResult> HandleAsync(
        CreateDraftCommand command,
        CancellationToken cancellationToken)
    {
        // Operation code.
    }
}
```
