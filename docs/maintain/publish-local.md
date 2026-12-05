# Publish a Local Toolchain

## Name

`litespec-maintain publish-local` packs the checkout's CLI, analyzers and npm packages into a local feed and moves a consumer onto that build, or pins the consumer to a CI-published build instead.

## Synopsis

```bash
litespec-maintain publish-local --consumer <path> [--feed <dir>] [--from-ci <run>] [--fast] [--help]
```

## Description

A maintainer hands a consumer the current branch's CLI, analyzers and npm packages without waiting for NuGet or npm: one command packs them at one dev version, points the consumer at them, and restores its tool and its npm packages. The dev version is the manifest release with a `-dev.<yyyyMMddHHmmss>` suffix in UTC, so each run names the build it packed.

The command first builds the frontend reader bundle from its sources in `apps/cli/fe-reader`, so the tool package embeds the current bundle instead of a stale one.

It then packs `LiteSpec.Cli` as the top-level tool package, the framework-dependent runtime package, and the native package of the machine the command runs on, and `LiteSpec.Analyzers`, into the feed, which defaults to `.agents/local-feed` under the consumer. It adds a `litespec-local` source to the consumer's `nuget.config`, keeping the other sources, and creates the config when the consumer holds none. It sets the `LiteSpec.Cli` version in `.config/dotnet-tools.json`, creating the manifest when the consumer holds none, and sets `LiteSpec.Analyzers` in every `Directory.Packages.props` under the consumer that declares it. A project file that references the analyzers directly keeps its version, and the command names each such file so the maintainer moves it by hand. It then runs `dotnet tool restore` in the consumer.

The command also packs `@litespec/ui-svelte` and `@litespec/eslint-plugin` with `pnpm pack` at the same dev version into the `npm` folder of the feed, for example `.agents/local-feed/npm/litespec-ui-svelte-7.0.0-dev.20261202113000.tgz`. It stamps the dev version into each package.json for the pack and writes the committed version back afterwards. Each consumer `package.json` that names either package in a dependency section gets a `file:` reference to the tarball, relative to that `package.json`, and the command then runs `pnpm install --no-frozen-lockfile` in the consumer. A consumer that names neither package is left alone, so a frontend adopts the packages by adding them to its `package.json` once, for example `"@litespec/ui-svelte": "7.0.0"` in Claimwick's `apps/web/package.json`, and running the command.

With `--fast`, the command still builds the frontend reader first and packs only the framework-dependent tool package, the analyzers and both npm packages, skipping the native package of the machine the command runs on. A fast run pins the consumer exactly as a full run does: the same dev version in the tool manifest and every central package file. The top-level tool package of a fast run lists only the framework-dependent build, so the consumer restore installs that build and needs no native package in the feed.

With `--from-ci <run>`, the command packs nothing and builds nothing, leaving every `package.json` alone: it pins the consumer to the build the dev-feed workflow published from that CI run, the manifest release with a `-dev.<run>` suffix, leaving the feed and the `nuget.config` alone. It still sets the tool manifest and every central analyzer version, still names direct analyzer pins, and still runs `dotnet tool restore` in the consumer. A local feed lives on one developer's disk, which the consumer's CI cannot read; a CI build lives on GitHub Packages, so the consumer's CI restores the exact build its developers use.

The restore needs the GitHub Packages source. The consumer's CI adds it in a CI-only NuGet config, kept beside the committed `nuget.config` but never merged into it, so a developer's local restore never depends on a token. The config carries the `litespec-ci` source and the token the CI job holds:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="litespec-ci" value="https://nuget.pkg.github.com/Litenova-Solutions/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <litespec-ci>
      <add key="Username" value="ci" />
      <add key="ClearTextPassword" value="%GITHUB_PACKAGES_TOKEN%" />
    </litespec-ci>
  </packageSourceCredentials>
</configuration>
```

The CI job passes that config to each restore: `dotnet tool restore --configfile nuget.ci.config` and `dotnet restore --configfile nuget.ci.config`. A developer who restores the pinned build on their own machine adds the same source to their machine's NuGet config instead.

The command prints every file it changed. A broken tool manifest or NuGet config fails the run before the first pack, so a slow pack never runs for a consumer the command cannot finish.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--consumer <path>` | none, required | Selects the consumer folder holding `.litespec/project.yaml`. |
| `--feed <dir>` | `.agents/local-feed` under the consumer | Selects the package feed folder; a relative path resolves under the consumer. Cannot be combined with `--from-ci`. |
| `--from-ci <run>` | off | Pins the consumer to the CI build of this run number instead of packing locally. |
| `--fast` | off | Packs only the framework-dependent tool package and the analyzers, skipping the native package of the machine. Cannot be combined with `--from-ci`. |
| `--help` | off | Prints the synopsis, the options, and the exit codes, then exits zero. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The consumer was moved onto the packed or pinned build. |
| `1` | A publish step failed: the feed could not be created, a pack failed, a file could not be written, or the tool restore or the `pnpm install` failed. |
| `2` | The usage is invalid, or the consumer, the release, or a consumer file is unreadable. |

## Examples

Hand a consumer the current branch's build:

```bash
litespec-maintain publish-local --consumer ../consumer
```

Publish into another feed folder:

```bash
litespec-maintain publish-local --consumer ../consumer --feed ../consumer/.agents/next-feed
```

Skip the native package:

```bash
litespec-maintain publish-local --consumer ../consumer --fast
```

Pin a consumer to a CI build:

```bash
litespec-maintain publish-local --consumer ../consumer --from-ci 42
```

## Underneath

The run first builds the frontend reader with `pnpm --dir apps/cli/fe-reader build`; a failed build stops the run before the first pack. The packs reuse the release settings: the `Release` configuration, `-p:Version` at the dev version, the top-level tool package, the framework-dependent runtime package, and the native package of the machine's runtime identifier. A fast run packs the top-level tool package, the framework-dependent runtime package, and the analyzers, skipping the native package. Every run holds the committed lock files aside during the packs and writes them back, because each pack restores at the dev version and rewrites them. The npm packs run `pnpm pack` in each package folder; the `prepack` script of `@litespec/ui-svelte` builds it first, so its tarball always carries a fresh `dist`.

A CI build carries the manifest release with a `-dev.<run number>` suffix, packed in `Release` by the dev-feed workflow on a `release/*` branch and pushed to GitHub Packages. The restore runs `dotnet tool restore` in the consumer. Nothing beneath this command is separately runnable.
