# .NET Stack

**Stack:** dotnet

**Concern:** records

This page states what the .NET 11 `dotnet` backend stack applies and how its reader links C# code with records. It is for developers who set up a .NET backend and need the model builder to see their code. A project naming `dotnet` in the `stacks` of its `.litespec/project.yaml` gets every page in this folder with its checks, and the reader follows each mark to its record.

## Concepts

### Marks and Their Lookup

A mark is the link between a code element and the record it implements, proves, or follows. A handler, an endpoint, an aggregate root and its methods, a domain event, a refusal type, and a test each name what they serve through a mark. Marks have one closed form: the `implements`, `proves`, or `follows` XML documentation tag on the marked element. There is no attribute mark form and no setting that selects a mark style.

Claimwick's reimburse-expense handler carries `/// <implements>use-case/spending.reimburse-expense</implements>`. Its approver-reminder event handler carries `/// <implements>reaction/spending.send-approver-reminder-on-expense-submitted</implements>`.

Supporting artifacts carry facet-qualified marks. A primary implementation mark stays bare and asserts proof. A supporting artifact names the facet it implements with a closed facet vocabulary, so reverse traceability reaches definitions, validators, message parts, persistence parts, standalone payload and row files, split state files, event translators (`IDomainEventTranslator<T>` with `domain-event/<id>#translation`), module contexts (`ModulePart` with `module/<id>#context`), and module entries (`IModule` with bare `module/<id>`) without tripping `use-case-unimplemented`.

The closed facet vocabulary includes `#authorization`, `#audit`, `#tenancy`, `#idempotency`, `#hold`, `#validation`, `#translation`, `#context`, `#payload` on a domain-event or contract-event payload file, `#state` on an aggregate state base, case, or payload file, `#closed-set` on a closed-set file, and `#identifier` on a typed identifier file. Process step methods carry `process/<id>#step-<act>`, SQL migrations carry `-- <follows>migration/<id></follows>`, and `dotnet build` reports `LS5016` for an invalid facet or proof plane and `LS2072` for raw cross-module command construction outside generated dispatch factories.

A `proves` mark on a test proving `scenario/*` or `rule/*` accepts an optional closed proof-plane facet (`#domain`, `#integration`, `#http`, or `#live`), enforcing `minPlane` when the scenario declares one, while keeping `#` intact on `litespec/<page>#<slug>` and `<project>/conventions#<slug>` targets.

### Results the Reader Proves

Injected repositories prove `writes`: a repository serves the aggregate its implementing class names in an `implements` mark, or, with no such mark, the aggregate its interface names. Returned codes prove declared results and refusals, dispatch calls prove declared effects, and test marks with the latest test run prove each scenario. The builder computes verified status from TRX or JUnit XML written under `paths.testResults`: a JUnit `testcase` proves a Behavior scenario by carrying the scenario id in a `litespec.proves` property, one property per scenario or several ids separated by commas in one value.

### Hosts and Roots

A backend serves its use cases from the closed WebApi host project at `apps/api/src/Hosts/{Product}.WebApi/`, and runs background work from the closed Worker host project at `apps/api/src/Hosts/{Product}.Worker/` when the product has background work, or inside the WebApi host when it does not. The reader reads those closed host projects by product name, with no glob or list setting naming them. A host project outside those closed roots, such as a command-line host, is not a stack root.

A closed root matching no folder reads no source, so the builder reports `reader-missing` beside the unimplemented findings instead of letting them read as product gaps. The required closed roots are the modules root `apps/api/src/Modules/`, the Kernel project `apps/api/src/{Product}.Kernel/`, and the WebApi host. The Worker host is the one optional closed root: when its folder exists the reader reads its jobs, and a product with no Worker folder has no Worker root to report. No other closed root is skipped silently.

### Persistence Providers and Read Contexts

The .NET 11 stack supports exactly three closed persistence bindings: `postgresql` with `marten`, embedded `sqlite` with `efcore`, and `postgresql` with `efcore`. `stackConfig.dotnet.persistence` names the selected `provider` and `orm` as one of those three pairings, and `litespec init --persistence` selects `marten`, `efcore`, or `efcore-postgresql` for them. No other pairing is valid: any other provider and ORM pair fails schema validation and fails loudly at sync time, and no pairing is supplied by default when the project omits it. A Marten query handler reads through `IQuerySession`; an EF Core query handler under either `efcore` binding reads through the project's `IReadDbContext`, backed by `DbContext`, with typed identifiers and values translated by EF Core value converters.

The bootstrap starters map to the bindings: `dotnet-svelte` for `postgresql` with `marten`, `dotnet-svelte-efcore` for `sqlite` with `efcore`, and `dotnet-svelte-efcore-postgresql` for `postgresql` with `efcore`.

### Generated Values and Tables

The record states each identifier and refusal code once. Generated domain events and rule exceptions are internal sealed non-partial `sealed class` types in the flat generated-only `Events/` and `Exceptions/` folders with zero subfolders and zero hand-written files, each complex payload part is a standalone top-level `sealed class` file beside its owner with zero nested types, and the generator writes the value into the generated type from the mark and the record, so no hand-written partial companion and no hand-written copy of the value exists beside it. The event `Classification` is the event identifier, and the exception `Code` is the `code` of the refusal result its rule names.

Each generated table has one source: `LiteSpecRegistry` answers a message type's use case, a marked type's use case, a message type's grant, and an operation name's use case, while compile-time `LiteSpecHostOperations` gives host assemblies `OperationUseCases`, `OperationPermissions`, `OperationRefusals`, and `DomainEventTranslations` without runtime assembly scanning. `LiteSpecPermissions` holds one constant and one entry per `permission/` record, and `LiteSpecRoles` holds each role's scope and the permissions its record allows. When the team adds a permission to Claimwick's `role/finance` record, `LiteSpecRoles.Of("role/finance").Permissions` carries it at the next build with no hand-written table to update.

A C# file with zero type declarations is forbidden in a claimed layer: `dotnet build` reports `LS3011` at Error severity and `litespec check` reports `comment-only-file`, except for `AssemblyInfo.cs`, `GlobalUsings.cs`, and assembly-attribute-only files, so a comment-only file never stands in for a generated or hand-written type.

### Test Runners and the Mutation Gate

Every .NET test project references `xunit.v3` 4.x on `Microsoft.Testing.Platform`, with the root `global.json` naming that host and no separate older host. The locked test stack also includes `AwesomeAssertions` always in `AssertionScope` (`AwesomeAssertions.Execution.AssertionScope`), `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`, `LiteBus.Testing.*` at `8.3.0` or later, `Microsoft.AspNetCore.Mvc.Testing`, and `NetArchTest`. A `postgresql` project adds `Testcontainers.PostgreSql`, and a project with HTTP external systems adds `WireMock.Net`. No test project references LightBDD or NSubstitute. Each test package resolves at the version `litespec.manifest.yaml` pins, including `Microsoft.Testing.Extensions.TrxReport` and `Microsoft.Testing.Extensions.CodeCoverage`.

A PostgreSQL integration test project starts the pinned PostgreSQL in a Testcontainers container that starts and stops with the test run. A SQLite integration test project uses an isolated file-backed database and the real EF Core provider, so it needs no database container. The mutation gate runs the Stryker.NET runner pinned in the root tool manifest, so a developer and CI run the same mutants against the same tool.

## Standards

### Read .NET Code Through the Stack Reader

**ID:** `litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader`

**Strength:** required

**Statement:** The .NET stack reader MUST read marks as XML documentation tags (`implements`, `proves`, and `follows`), injected repositories, returned codes, dispatch calls, aggregate method calls, raised events, and test results.

**Rationale:** Each check at level S reads one of those shapes. The mark links a code element to its record: a handler, an event handler, an endpoint, an aggregate root and its methods, a domain event, a refusal type, and a test each name what they serve. Marks have one closed form, the XML documentation tag, so every reader and analyzer reads the same shape from the documentation the project already generates. An attribute form is not read as a mark.

Injected repositories prove `writes`: a repository serves the aggregate its implementing class names in an `implements` mark, or, with no such mark, the aggregate its interface names. Returned codes prove declared results and refusals, and dispatch calls prove declared effects. The reader reports `behavior-unrecorded`, `use-case-unimplemented`, `write-undeclared`, `result-undeclared`, `effect-undeclared`, and `refusal-unimplemented` from code.

Test marks with the latest test run prove each scenario, and the reader reports `proves-unreached` and `use-case-scenario-missing` from tests. The reader also reads the options classes binding keyed settings, through each class's `SectionName` constant and properties. Checks at level S block where this reader is qualified and report elsewhere.

**Example:** Claimwick's reimburse-expense handler carries `/// <implements>use-case/spending.reimburse-expense</implements>`, and its approver-reminder event handler carries `/// <implements>reaction/spending.send-approver-reminder-on-expense-submitted</implements>`.

**Reviewed for:** Does the .NET reader read every shape the statement names? Check the stack reader source for marks, injected repositories, returned codes, dispatch calls, aggregate method calls, raised events, and test results.

### Read Every Declared Web and Worker Host

**ID:** `litespec/packs/dotnet/stack#read-every-declared-web-and-worker-host`

**Strength:** required

**Statement:** The .NET stack reader MUST read every closed host project for the product: the WebApi host at `apps/api/src/Hosts/{Product}.WebApi/` and the Worker host at `apps/api/src/Hosts/{Product}.Worker/` when that folder exists.

**Rationale:** A backend serves its use cases from the WebApi host and runs background work from the Worker host or inside the WebApi host. Each host holds the endpoints or jobs it serves. Reading only one host leaves the use cases that only the other host serves looking unimplemented. The closed host folders derive from the product name, so no glob or list setting names a host and no host is read through a second shape.

Each closed host is therefore a source root of the read. A host project outside those closed folders, such as a command-line host, is not a stack root.

**Example:** Claimwick serves member requests from its WebApi host and approver-reminder jobs from its Worker host, so the reader reads the endpoints of the first and the jobs of the second.

**Checked by:** `litespec check` reports `reader-missing` (level S) for the closed WebApi host folder when it does not exist, and reads the handlers, endpoints and jobs of each closed host folder that exists.

### Report a Stack Root That Matches No Folder

**ID:** `litespec/packs/dotnet/stack#report-a-stack-root-that-matches-no-folder`

**Strength:** required

**Statement:** The model builder MUST report `reader-missing` for each required closed .NET stack root that matches no folder: the modules root, the Kernel project, and the WebApi host.

**Rationale:** A root matching no folder reads no source, so the records that source would implement are not gaps in the product. The tool read nothing where it expected code. Reporting the missing root beside the unimplemented findings lets a reader tell a reader gap from a product gap. The closed roots derive from the product name, so no root is supplied by a silent default and no required root is skipped silently. Only the Worker host folder is optional, because a product may run its jobs inside the WebApi host.

**Example:** A library project with no `apps/api/src/Modules/` folder reports `reader-missing` for that closed modules root instead of reporting every aggregate and use case as unimplemented.

**Checked by:** `litespec check` reports `reader-missing` (level S) naming the closed root and the folder that does not exist.

### Generate Runtime Values from the Records

**ID:** `litespec/packs/dotnet/stack#generate-runtime-values-from-the-records`

**Strength:** required

**Statement:** A domain event `Classification` and a domain exception `Code` MUST equal the values their records state.

**Rationale:** The record states each identifier and refusal code once. A second hand-written copy in code is a second source that drifts. Generated domain events and rule exceptions are internal sealed non-partial `sealed class` types in flat generated-only `Events/` and `Exceptions/` folders, and the generator writes the value into the generated type from the mark and the record, so no hand-written partial companion and no hand-written copy exists beside it.

The event `Classification` is the event identifier, and the exception `Code` is the `code` of the refusal result its rule names.

**Example:** Claimwick's submitted-expense event is the sealed generated type in `Events/ExpenseSubmittedDomainEvent.generated.cs`, and the generator writes its classification into that type:

```csharp
/// <implements>domain-event/expense.submitted</implements>
internal sealed class ExpenseSubmittedDomainEvent : IDomainEvent
{
    public ExpenseSubmittedDomainEvent(ExpenseId expenseId, Money amount)
    {
        ExpenseId = expenseId;
        Amount = amount;
    }

    public ExpenseId ExpenseId { get; init; }

    public Money Amount { get; init; }

    public const string Classification = "domain-event/expense.submitted";
}
```

**Checked by:** `litespec check` reports `runtime-value-drift` (level S) when the generated `Classification` or `Code` differs from its record, and `dotnet build` reports `LS5005` for the same value and `LS1007` for a domain event that is not an internal sealed immutable class with an explicit constructor.

### Generate the Registry, Permissions, and Roles from the Records

**ID:** `litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records`

**Strength:** required

**Statement:** Code MUST read a use case's identity, its grant, a permission's facts, and a role's permission set from the classes the analyzer package generates from the marks and the records, never from a hand-written copy.

**Rationale:** Each of these facts is written once, on a record or in a mark. A hand-written table of them is a second source that drifts the first time a record changes. The generator writes them per project.

`LiteSpecRegistry` answers a message type's use case (`UseCaseOf`), a marked type's use case (`UseCaseOfType`), a message type's grant (`GrantOf`), and in an API project an operation name's use case (`UseCaseOfOperation`). `LiteSpecPermissions` holds one constant and one entry per `permission/` record, and `LiteSpecRoles` holds each role's scope and the permissions its record allows. A role listing a permission missing from the records, and two records generating one name, stop at build time.

**Example:** When the team adds a permission to Claimwick's `role/finance` record, `LiteSpecRoles.Of("role/finance").Permissions` carries it at the next build with no hand-written table to update, and `LiteSpecRegistry.GrantOf(typeof(ReimburseExpenseCommand))` answers the reimbursement grant.

**Checked by:** `dotnet build` reports `LS5009` for two records generating one constant name, `LS5011` for a message two marked handlers serve with different use cases, and `LS5012` for a role allowing a permission no record declares.

## Conventions

None.
