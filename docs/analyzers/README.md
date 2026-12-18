# Overview

The `LiteSpec.Analyzers` package checks .NET server code against the LiteSpec standard while the compiler runs, and reports each break in the editor and the build. The package checks layer boundaries, modeling in Domain (the layer that holds business rules), naming across the Kernel, Platform, and module projects, and traceability from code to records in every layer, with ten proof rules for test projects. Every diagnostic links to the provision it enforces, and the [Analyzer rules overview](rules/README.md) lists all 132 rules, each with its own reference page.

## How the Pages Fit Together

Start with [Check .NET Code with the Analyzers](check-dotnet-code-with-the-analyzers.md): it installs the package once for every project, confirms that each file resolves to the right layer, walks through reading and fixing the first findings, and shows how to record a waiver when a finding is wrong for the project. When a build names a rule ID, open that rule's page from the [Analyzer rules overview](rules/README.md): the page states which provision the rule enforces, where the diagnostic sits, what the rule ignores, and how to fix the code, with a failing example beside a passing one. Every diagnostic also carries a help link of the form `https://litespec.dev/7.0.0/<page>/#<slug>`. An error in the editor therefore opens the provision the rule enforces.

## How a Rule Decides to Run

Whether a rule runs on a file comes down to four facts.

### Claimed Record Layers

The record layers the project claims in `layers` in `.litespec/project.yaml` decide which rules run at all. The build props read that block into the `LiteSpecImplementation` and `LiteSpecProof` properties and make them visible to the compiler, and a project can also set either property itself to name another practice.

A project that claims neither layer runs no rule, and the generator writes no source and reports no diagnostic. A claim of Implementation with either practice runs the traceability rules `LS5003` to `LS5006`, `LS5009`, and `LS5011` to `LS5017`, and `LiteSpecImplementation` set to `litespec` also runs every architecture rule. A claim of Proof runs `LS4001` to `LS4010`. An absent property reads as `litespec`, which matches what a project with no `layers` block claims.

### File Layers

The analyzers work out each file's layer from its top folder in the module. A file under a `Domain/`, `Application/`, `Ports/`, `Infrastructure/`, or `WebApi/` folder takes that layer. Test files take Test.

Three assembly name suffixes name project roles: `Claimwick.Kernel` reads as Domain, so the business values answer the Domain rules; `Claimwick.Platform` reads as Infrastructure; and `Claimwick.Api` reads as WebApi beside the `WebApi` and `Worker` hosts. A module project such as `Claimwick.Spending` lists no layer: each of its files takes its layer from its folder, as above.

A rulebook model project under a `Rulebooks/` folder named `<Product>.<Area>` reads as Domain, so its code answers the Domain rules. A variant set project named `<Product>.<Area>.<Variant>` holds data only and reads as no layer, so only `LS2039` checks its files.

### Rule Layers

Each rule runs only in the layers its provision covers:

- Domain rules (`LS1001` to `LS1027`) run on Domain files, except `LS1014`, which runs in every production layer, `LS1020`, which runs in Domain and Application, and `LS1023` and `LS1026`, which run in every production layer.
- `LS2001` runs on Application, Infrastructure, WebApi, and Worker files.
- `LS2004`, `LS2005`, `LS2007`, `LS2009` to `LS2016`, `LS2032` to `LS2034`, `LS2037`, `LS2042`, `LS2043`, `LS2046`, `LS2047`, and `LS2053` run on Application, Infrastructure, and Worker files.
- `LS2035` runs on Application and Infrastructure files. `LS2036` runs on Application, Ports, Infrastructure, WebApi, and Worker files.
- `LS2003` and `LS2006` run on WebApi files, as do `LS2056` to `LS2059`.
- `LS2045`, `LS2048`, `LS2049`, `LS2050`, and `LS2054` run on Application files. `LS2051` runs on ReadModels files. `LS2052` runs on Infrastructure files. `LS2055` runs on Platform files.
- `LS2018` runs on Application, Ports, and WebApi files.
- `LS2019`, `LS2020`, `LS2038`, and `LS2040` run on every layer except Test.
- `LS2039` runs on variant set files.
- `LS2021` runs on Domain, Application, and Infrastructure files of the modules project, and `LS2022` on every layer except Test.
- `LS2023`, `LS2024`, and `LS2026` run on every layer except Test. `LS2025` runs on Infrastructure files inside a port adapter folder, and `LS2027` on Application files. `LS2028` runs in one-project-per-module compilations on every layer except Test. `LS2029` runs on every module layer except Test and on the Platform, and `LS2030` on Contracts projects. `LS2031` runs on Domain files and Contracts projects.
- Style rules (`LS3001` to `LS3008`) run in every production layer, with `LS3006` to `LS3008` reporting at warning severity; `LS3009` runs on Application files.
- `LS4001` to `LS4010` run in test projects.
- `LS5003` and `LS5004` run in every layer, checking the kinds each layer holds.
- `LS5005` and `LS5006` run in Domain.
- `LS5009` runs in Domain, Application, Infrastructure, and WebApi, where the generator writes permission constants.
- `LS5011` runs in every layer, where the generator writes the registry.
- `LS5012` runs in Domain, Application, Infrastructure, and WebApi, where the generator writes role entries.
- `LS5013` runs where the generator writes exception parts.
- `LS5014` runs in every layer, including Test, on each type a file declares with a development-shortcut tag.
- `LS5015` runs in every claimed compilation, on each source file that resolves to no architecture layer.
- `LS2070` and `LS2071` run on Application, Infrastructure, and Worker files, as the [LS2070](rules/ls2070.md) and [LS2071](rules/ls2071.md) pages state. `LS2072` runs in every claimed production layer outside the owning module, as the [LS2072](rules/ls2072.md) page states. `LS2073`, `LS2074`, `LS2075`, and `LS2077` run on Application and Worker files, and `LS2076` runs on Application files. `LS5016` runs in every layer, as the [LS5016](rules/ls5016.md) page states, and `LS5017` runs on claimed Application files, as the [LS5017](rules/ls5017.md) page states.

The analyzers skip generated code.

### Decision Time

Most rules decide as the compiler reads each declaration. Rules `LS1003`, `LS1004`, `LS2026`, and `LS3004` wait until the end of compilation, when every type is known.

## How a Rule Reads Records

A traceability rule reads the records that the code marks name. The package adds `.litespec/project.yaml` and the record pages as additional files, and each rule indexes the records under the docs roots the project file names. When no project file is in reach, or a docs root cannot be resolved, every traceability rule and the generator stay silent; the CLI owns that configuration error.

Every finding is an error, because every check level blocks. A finding covered by a live waiver stays silent: a waiver is live while it has no `expiresOn` date or its date has not passed.

An `.editorconfig` entry for the rule id overrides the computed severity, and lowering a rule project-wide needs a waiver record behind it.

## Severity and Compiler Support

Every rule reports an error and is enabled by default, so a finding fails the build. `LS3005` reports at info severity instead, because the primary-constructor advice is advisory: it never fails the build on its own. `LS1011` and `LS3006` to `LS3008` report at warning severity as review signals. The package keeps them and the traceability rules out of a project's warnings-as-errors promotion, so a parameter budget finding and a severity the project lowered stay warnings instead of failing the build. A project lowers a rule's severity in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.LS1011.severity = warning
dotnet_diagnostic.LS3004.severity = none
```

When a project sets the enforced Standard aside, it records a waiver covering the provision instead of suppressing the diagnostic silently.

The package targets `netstandard2.0` and needs the .NET 11 SDK, which the manifest names as the .NET stack release. Older compilers cannot load the analyzers.

## Detection Limits

Several rules match names instead of project references, because Domain holds no reference to the outer-layer packages. Judge these findings against the lists below.

`LS1001` reports a Domain use whose namespace is outside the allowlist. A base class library namespace matches only when it equals an allowed entry exactly:

```text
System
System.Buffers
System.Buffers.Text
System.Collections
System.Collections.Generic
System.Collections.Immutable
System.Collections.ObjectModel
System.ComponentModel
System.Diagnostics
System.Diagnostics.CodeAnalysis
System.Globalization
System.Linq
System.Numerics
System.Runtime.CompilerServices
System.Security.Cryptography
System.Text
System.Text.RegularExpressions
System.Threading
System.Threading.Tasks
```

Four entries in that list allow only pure base class library types: `System.Diagnostics` allows `UnreachableException` and debugger attributes (`DebuggerDisplayAttribute`, `DebuggerBrowsableAttribute`, `DebuggerBrowsableState`, `DebuggerStepThroughAttribute`), `System.Security.Cryptography` allows deterministic hash types (`SHA256`, `SHA384`, `SHA512`, `HMACSHA256`, `HMACSHA384`, `HMACSHA512`, `CryptographicOperations`), `System.Threading` allows `CancellationToken`, and `System.Threading.Tasks` allows `Task` and `ValueTask` only on a repository interface (`LS1019` separately limits where a task-returning Domain method may stand). Reading `Name` on a `System.Type` value passes even though `Name` is inherited from `System.Reflection.MemberInfo`.

Every other external namespace reports, including `System.IO`, `System.Net.Http`, `System.Net.Sockets`, `System.Diagnostics.Process`, `System.Reflection`, and `System.Text.Json`, and every unapproved third-party package namespace. A namespace that only shares a prefix with an allowed entry, such as `System.Collections.Concurrent` or `System.Text.Json`, does not match. Domain namespaces, Kernel namespaces, `LiteSpec` namespaces, and rulebook model namespaces are not foreign namespaces. A same-product type from the Application, Ports, Infrastructure, or WebApi layer still reports as that layer, except a value type or an exception from a Contracts project or folder.

The other name-based checks work the same way:

- An aggregate is any class that derives from a class named `AggregateRoot` with one type argument, in any namespace.
- A child entity is any class that derives from a class named `Entity` with one type argument, in any namespace.
- A Domain exception is any exception that derives from a class named `DomainException`, which itself derives from `System.Exception`.
- A domain event is any type that implements an interface named `IDomainEvent`.
- A module event is any type in a Contracts project carrying a mark that names a `module-event/` record, and an integration event is any type in a Contracts project carrying a mark that names an `integration-event/` record.
- A command handler is any class whose name ends in `CommandHandler` or that implements an interface named `ICommandHandler`.
- A query handler is any class that implements an interface named `IQueryHandler`.
- An endpoint is any class that implements an interface named `IEndpoint`.
- An event handler is any class that implements an interface named `IEventHandler` or `IDomainEventReaction`. A job is any class that derives from a class named `BackgroundService` or implements an interface named `IHostedService`.
- An event handler handles the event its `IEventHandler<TEvent>` type argument names.
- A use-case result is any type whose name ends in `QueryResult` or `CommandResult`.
- A repository variable is any parameter, field, or local typed as an interface named `I{Name}Repository`.
- A session is any type named `IDocumentSession`, any type named `DbContext`, or any subclass of a type named `DbContext`.
- A rulebook model is a project under a `Rulebooks/` folder named `<Product>.<Area>`, and a variant set is one named `<Product>.<Area>.<Variant>`; a referenced assembly of the set shape counts when the compilation also references its model.
- A rulebook key is any type implementing an interface whose name ends in `RulebookKey`, or any type named `*Key` in a rulebook model project.
- A test is any method carrying an attribute named `Fact`, `Theory`, `Scenario`, `Test`, `TestCase`, `TestCaseSource`, `TestMethod`, or `DataTestMethod`. An assertion is any call to a member of a type named `Assert`, or to a method whose name starts with `Assert`.

What each rule reports on a match is stated on its rule page: see the [Analyzer rules overview](rules/README.md).

The analyzer does not check that a `Guid` inside an identifier is a version 7 value. Create the value with `Guid.CreateVersion7` and pass it in; that also satisfies `LS1009`.

## Pages in This Section

- [Check .NET Code with the Analyzers](check-dotnet-code-with-the-analyzers.md): install the package once, read the first findings, keep them as build errors, and lower one only where a waiver allows it.
- [Analyzer rules overview](rules/README.md): find the reference page for each rule, grouped by layer.
