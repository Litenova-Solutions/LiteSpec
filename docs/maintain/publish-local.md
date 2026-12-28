# Publish Local Toolchain (`litespec-maintain publish-local`)

`litespec-maintain publish-local` packs the current LiteSpec checkout (`LiteSpec.Analyzers`, `LiteSpec.Cli` top-level, framework-dependent, and NativeAOT packages, plus LiteSpec npm packages) into a local feed inside a consumer repository and pins all references in one command.

## Usage

```bash
dotnet run --project apps/maintain/src/LiteSpec.Maintain -- publish-local --consumer <path> [--fast]
```

## What Publish Local Updates

1. Packs `LiteSpec.Analyzers` and `LiteSpec.Cli` with a timestamped dev version (`7.0.0-dev.<timestamp>`) into `<consumer>/.agents/local-feed` (or the configured feed folder). Pass `--fast` to skip the platform NativeAOT pack during quick iteration.
2. Ensures `NuGet.Config` registers the `litespec-local` package source.
3. Pins `LiteSpec.Cli` in `.config/dotnet-tools.json` and updates `LiteSpec.*` package versions in `Directory.Packages.props` and `.csproj` files.
4. Repacks `@litespec/eslint-plugin` and `@litespec/ui-audit` tarballs when the consumer references them.
5. Aligns `reviewedLiteSpecVersion` in `.litespec/project.yaml` to the base release (`7.0.0`) without writing dev suffixes into `.litespec/`.
