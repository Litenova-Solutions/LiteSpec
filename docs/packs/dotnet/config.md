# .NET Configuration

**Stack:** dotnet
**Concern:** workspace

This page states how a .NET 11 backend pins SDKs, packages, and local tools, and how module options bind configuration sections at startup.

## Concepts

### The Four Pinning Files

Four fixed files govern every build: `global.json` pins the .NET SDK, `apps/api/Directory.Build.props` sets target framework, nullability, and warnings-as-errors, `apps/api/Directory.Packages.props` manages central NuGet versions, and `.config/dotnet-tools.json` pins local CLI tools.

### Module-Root Options Classes

Each module binds operator configuration in a `public sealed` class under module-root `Options/{Name}Options.cs`, declaring a non-empty `public const string SectionName` constant and validated on startup via `AddOptions<TOptions>()...ValidateOnStart()` in `{Module}Module`. Legacy `Application/Settings/` folders are retired (`LS2103`).

## Standards

### Bind Every Keyed Setting in One Options Class

**ID:** `litespec/packs/dotnet/config#bind-every-keyed-setting-in-one-options-class`

**Strength:** required

**Statement:** Each module configuration class MUST live under module-root `Options/{Name}Options.cs` as a `public sealed` class declaring `public const string SectionName` and properties spelling each keyed setting's `configurationPath`, registered with `ValidateOnStart()`.

**Rationale:** Startup-validated options classes fail fast on boot instead of running with silent defaults, and placing them at module-root `Options/` keeps operational configuration out of Domain and Application handlers. This provision binds `litespec/core/use-cases#bind-every-keyed-setting-in-one-marked-element` for .NET.

**Example:** Claimwick's `InvoiceIssuerOptions` in `Options/InvoiceIssuerOptions.cs` declares `public const string SectionName = "Billing:Issuer";` and validates required legal fields in `BillingModule.AddBillingModule(...)` via `.ValidateOnStart()`.

**Checked by:** `dotnet build` reports `LS2103` for retired `Application/Settings/` folders and `LS2104` for an `Options/*Options.cs` class that is not `public sealed` or misses `SectionName`; `litespec check` reports `setting-unimplemented`, `setting-key-drift`, and `options-validation-missing`.

## Conventions

None.
