# Check .NET Code with the Analyzers

Install the analyzer package once for the backend projects and their tests, read and fix the first errors, and record a deliberate waiver where a finding is wrong for the project. The LiteSpec Roslyn analyzers report breaks in LiteSpec .NET rules as compiler errors on every build, so a team sees each break in the editor instead of finding it in review. Each step names the standard it satisfies, and the guide adds no rule of its own.

## Prerequisites

You need:

- The .NET 11 SDK, which the manifest names as the .NET stack release.
- A solution laid out with the business projects and hosts that [the .NET architecture page](../packs/dotnet/architecture.md) requires: the Kernel, Platform, and module projects, plus a WebApi host for composition and HTTP plumbing.
- One shared build file imported by every project, such as `apps/api/Directory.Build.props`, with central package management enabled as [the .NET configuration page](../packs/dotnet/config.md) describes.

## Procedure

### 1. Add the Package Once for Every Project

Put a single `PackageReference` in `apps/api/Directory.Build.props` so every project inherits the analyzers:

```xml
<ItemGroup>
  <PackageReference Include="LiteSpec.Analyzers" Version="7.0.0" PrivateAssets="all" />
</ItemGroup>
```

`PrivateAssets="all"` keeps the analyzer out of any package you publish. Keep the version in one central place, which satisfies `litespec/workspace/dependencies#pin-every-dependency-version-centrally`: with central package management, declare it in `apps/api/Directory.Packages.props` instead:

```xml
<PackageVersion Include="LiteSpec.Analyzers" Version="7.0.0" />
```

and drop `Version` from the `PackageReference`. Do not add a second copy in any project file. For an unreleased build, consume the package through a local feed instead of a project reference, as `litespec/packs/dotnet/packages#run-litespec-analyzers-in-the-business-projects-and-hosts` shows.

### 2. Confirm the Layout

A rule only runs in the layers its provision covers, so next confirm that every file resolves to the layer you mean.

#### Resolve File Layers

The analyzers read the layer from the file's top folder in the module, as the [Analyzers overview](README.md) describes; test files resolve as Test. A module project lists no layer itself: each of its files takes its layer from its folder. This step puts in place the Kernel, Platform, and module projects with their hosts from [the .NET architecture page](../packs/dotnet/architecture.md).

#### Check the Record Layer Claims

The package also follows the record layers the project claims. A project that claims the record model alone gets no findings from this package, and the generator writes no source. A claim of Implementation with `own` runs only the traceability findings `LS5009`, `LS5011`, and `LS5012`, so a project can mark its code in its own layout before taking on the layer rules. A claim of Implementation with `litespec` runs every rule. To name a practice for one project without changing `.litespec/project.yaml`, set the property in that project's file:

```xml
<PropertyGroup>
  <LiteSpecImplementation>own</LiteSpecImplementation>
</PropertyGroup>
```

An absent property reads as `litespec`. An empty property means the layer is not claimed, and any other value reads as `litespec`.

### 3. Build and Read the First Diagnostics

Build the solution:

```sh
dotnet build apps/api/Claimwick.slnx
```

Each finding is an error by default and fails the build, `LS1011` and `LS3005` to `LS3008` included. Each finding points at the provision it enforces. The v1 rules `LS1028` (aggregate root cohesion budget), `LS2103` (retired bucket folders), `LS2104` (module options contract), `LS2105` (provider-agnostic Domain and Application), and `LS3010` (banned vague production names) report the same way. A typical first line looks like this:

```text
error LS1002: Enum 'OrderStatus' models a closed set; use an abstract record with sealed cases and a stable Code (https://litespec.dev/7.0.0/backend/dotnet/domain/#model-every-closed-set-of-domain-values-without-enums)
```

The address at the end is the help link. It opens the provision the rule enforces, here `litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums`. Visual Studio lists the same error in the Error List with its ID, file, and line, and the tooltip carries the help link; in the terminal, `dotnet build` prints the line above.

### 4. Fix a Finding

Work through the findings one at a time, starting with the Domain layer. The two examples below cover the errors most projects see first; for anything else, open the rule's page from the [Analyzer rules overview](rules/README.md), which shows what the rule reports and how to fix the code.

#### Replace an Enum with a Closed Record Hierarchy

LS1002 reports every enum in Domain. Before:

```csharp
public enum OrderStatus
{
    Pending,
    Succeeded,
    Failed,
}
```

After the rewrite, in the shape [the .NET domain page](../packs/dotnet/domain.md#model-every-closed-set-of-domain-values-without-enums) shows:

```csharp
public abstract record OrderStatus
{
    public abstract string Code { get; }

    public static OrderStatus FromCode(string code) => code switch
    {
        "pending" => new OrderPendingStatus(),
        "succeeded" => new OrderSucceededStatus(),
        "failed" => new OrderFailedStatus(),
        _ => throw new OrderUnsupportedStatusException(code),
    };
}

public sealed record OrderPendingStatus : OrderStatus
{
    public override string Code => "pending";
}

public sealed record OrderSucceededStatus : OrderStatus
{
    public override string Code => "succeeded";
}

public sealed record OrderFailedStatus : OrderStatus
{
    public override string Code => "failed";
}
```

Boundary code turns a label into a case through `FromCode`. A label nobody recognizes fails validation instead of falling into a default case, and callers branch on the case type with a `switch` expression. Define `OrderUnsupportedStatusException` as a sealed `DomainException` subclass with a stable code, as `litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions` requires.

#### Pass Time in as an Argument

LS1009 reports any read of a clock, randomness, or new identifier in Domain, such as `DateTimeOffset.UtcNow`, `Guid.NewGuid`, or `Random.Shared`. Before:

```csharp
public void Publish()
{
    State = new PostPublishedState(DateTimeOffset.UtcNow);
}
```

After:

```csharp
public void Publish(DateTimeOffset publishedAt)
{
    State = new PostPublishedState(publishedAt);
}
```

The caller in Application supplies `publishedAt` from its own clock, and tests pass an explicit value, so Domain stays deterministic. This follows the `Publish` shape on [the .NET domain page](../packs/dotnet/domain.md#model-every-aggregate-lifecycle-with-state-records) and satisfies `litespec/core/backend-domain#pass-nondeterministic-values-into-domain`.

### 5. Let the Build Fail on Findings in CI

No further setup is needed: every rule is an error by default, so `dotnet build` already fails on a finding. The `build` job compiles the solution with `dotnet build <solution>`, which means a finding fails the pull request under `litespec/quality/ci#run-applicable-gates-on-every-pull-request`. [The continuous integration page](../quality/ci.md#run-applicable-gates-on-every-pull-request) lists the jobs each change selects. Lower a severity only where a waiver allows it, as the next step describes.

### 6. Record a Deliberate Waiver

When a finding is wrong for the project, record a waiver that covers the provision, with its reason, as [the waivers page](../core/waivers.md) describes. Keep the record at `.litespec/governance/waivers/<name>/<name>.yaml`, then suppress narrowly beside the code:

```csharp
#pragma warning disable LS1011 // waiver: .litespec/governance/waivers/domain-docs-deferred/domain-docs-deferred.yaml
public string LegacyLabel { get; }
#pragma warning restore LS1011
```

Or scope an `.editorconfig` entry to the single file:

```ini
[Claimwick/Legacy/LegacyLabels.cs]
dotnet_diagnostic.LS1011.severity = suggestion
```

That entry quiets `litespec/core/backend-domain#document-every-public-domain-contract` for one legacy file only. Never set a project-wide `none` without the record behind it: the waiver holds the reason, and the suppression quiets the compiler only where the record allows.

## Check

Confirm the setup with these checks:

- `dotnet build apps/api/Claimwick.slnx` lists no `LS` errors, or only ones a waiver covers.
- Add a temporary enum to a Domain folder and rebuild: the build reports `LS1002` naming the enum.
- Remove the enum and rebuild: the error is gone.
- Set `layers` in `.litespec/project.yaml` to `intent` and `behavior` only and rebuild: the build lists no `LS` diagnostics.
- With the enum in place, claim `implementation: own` and rebuild: the build still lists no `LS1002`.
- Set `implementation: litespec` and rebuild: `LS1002` returns.
