# Quickstart

Create a working Storefront workspace with `.litespec/` records, a .NET 11 + LitePersist + LiteBus + LiteVerify backend, and a Svelte 5 frontend, then run the full factory loop.

## Initialize a Starter Workspace

Run `litespec init` in an empty directory with `--preset dotnet-svelte` and `--bootstrap`:

```bash
mkdir storefront && cd storefront
litespec init --preset dotnet-svelte --size small --bootstrap --name Storefront
```

`init` writes `.litespec/project.yaml` stamped with the active release, copies the starter solution and Svelte frontend, replaces project placeholders, and runs `litespec sync`.

## Sync Derived Files and Agent Context

Run `litespec sync` after editing `.litespec/` YAML records:

```bash
litespec sync
```

`sync` formats YAML records at 88 columns using folded block scalars (`>-`), generates deterministic module constants (refusal codes, permissions, typed identifiers), refreshes `AGENTS.md` and `.agents/rules/`, and copies the active design skills into `.agents/skills/`.

## Check the Closed-World Contract

Run static validation across records, code placement, links, and sync freshness:

```bash
litespec check
```

To explain any finding code or Roslyn analyzer diagnostic offline without leaving the terminal:

```bash
litespec explain LS2104
litespec explain di-registration-missing
```

## Build and Verify

Build the backend solution (which runs every `LSxxxx` Roslyn analyzer as a build error) and execute the LiteVerify verification suite:

```bash
dotnet build apps/api/Storefront.slnx -v minimal
litespec verify
```

## Start the Warm Daemon or MCP Server

Keep a resident workspace daemon running during iterative edits so `litespec check` answers in under 150 ms:

```bash
litespec daemon start
litespec check
litespec daemon stop
```

To expose the warm model to an AI coding agent over MCP, point the agent configuration at `litespec serve` (see [Serve and MCP](../cli/serve.md)).
