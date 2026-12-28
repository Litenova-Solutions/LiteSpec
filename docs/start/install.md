# Install LiteSpec

Install `litespec` either as a standalone NativeAOT binary or as a pinned .NET local tool inside your repository. Both deliveries ship identical commands, schemas, templates, and compiled rule definitions.

## Standalone NativeAOT Binary

The NativeAOT binary requires no .NET runtime to run `litespec check`, `litespec explain`, `litespec serve`, or `litespec daemon`.

On Linux or macOS:

```bash
curl -fsSL https://github.com/Litenova-Solutions/LiteSpec/releases/latest/download/install.sh | sh
```

On Windows PowerShell:

```powershell
irm https://github.com/Litenova-Solutions/LiteSpec/releases/latest/download/install.ps1 | iex
```

Confirm the installed version:

```bash
litespec --version
```

## Pinned .NET Local Tool

Pinning `LiteSpec.Cli` in `.config/dotnet-tools.json` keeps every developer and CI runner on the exact release named by `reviewedLiteSpecVersion` in `.litespec/project.yaml`.

```bash
dotnet new tool-manifest
dotnet tool install LiteSpec.Cli --version 7.0.0
dotnet litespec --version
```

## Roslyn Analyzers and CodeFixes

Add `LiteSpec.Analyzers` to your backend solution's `Directory.Packages.props` and reference it from `Directory.Build.props` so every module project compiles under the full `LSxxxx` rule set and ships IDE CodeFixes automatically.

```xml
<ItemGroup>
  <PackageReference Include="LiteSpec.Analyzers" PrivateAssets="all" />
</ItemGroup>
```

## Local Development Checkout

When testing changes from a local LiteSpec repository checkout against a consumer repository, use [`litespec-maintain publish-local`](../maintain/publish-local.md) to pack `LiteSpec.Cli`, `LiteSpec.Analyzers`, and the npm packages into a local feed and pin the consumer in one step.
