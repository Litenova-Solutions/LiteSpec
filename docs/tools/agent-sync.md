# Agent Sync

## Name

`litespec agent sync` writes the thin root agent context, the path-scoped rule files, and the hook settings from the project's stacks and selected extensions only.

## Synopsis

```bash
litespec agent sync [--root <consumer>] [--check]
```

## Description

The command keeps the agent-facing files in step with the standard the project selected, so an agent that loads only the rules for the files it edits still answers every judgment provision that governs them.

The root `AGENTS.md` stays under 100 lines: what the project is, the stacks and extensions it selects, the commands to run, where the path-scoped rules live, and the golden slice pointers. The generated text lives inside the `agent-sync` marked region; every line outside that region is left byte for byte as it was. When `AGENTS.md` holds no region, the command inserts it after the first heading, or at the end when no heading exists; when the file is missing, the command writes it from the project title with the region after the heading.

Each selected stack gets one rule file per host: `.claude/rules/<area>.md`, `.cursor/rules/<area>.mdc`, and `.github/instructions/<area>.instructions.md`, where `<area>` is the stack id, except the dotnet stack. Each file scopes itself to its folders through its host frontmatter: `paths:` globs for Claude, `globs:` for Cursor, and `applyTo:` for GitHub. Each file holds only the unchecked judgment provisions of its area as one line each with its identifier, such as `- litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage: ...`. A project that selects no stack from a host's family writes no file for that family.

For the dotnet stack the command writes three layer rule files per host instead of one area file: `dotnet-domain`, `dotnet-application`, and `dotnet-infrastructure`, each under 40 lines with its layer paths.

For the dotnet stack the command also copies the two design skills into `.agents/skills/`: `litespec-domain-design` and `litespec-application-design`. The `AGENTS.md` block names both skills with one trigger sentence each: read the domain skill before changing a Domain aggregate, value object, domain service, or rulebook, and read the application skill before changing a use case, handler, reaction, job, read model, endpoint, tool adapter, port, or persistence slice.

For the svelte stack the command also copies the unified Svelte design skill into `.agents/skills/`: `litespec-svelte-design`. The `AGENTS.md` block names it with one trigger sentence: read the Svelte design skill before adding or restructuring a Svelte route. The copy comes from the `templates/skill/litespec-svelte-design/SKILL.md` template in the carried release, stamped with the release version, and `litespec agent sync --check` reports a drifted copy the same way it reports any other drifted generated file.

Two shared rule files cover the cross-cutting work. `.claude/rules/spec-writing.md` scopes to `.litespec/**/*.yaml` and carries the YAML clarity rules of the [Writing](../core/writing.md) page with the project's brand voice from `.litespec/product.yaml`. `.claude/rules/ui-routes.md` scopes to the frontend route folders and carries the single-job route guidance with the route provisions.

The command merges the hook block into `.claude/settings.json`: a `PostToolUse` entry on `Edit|Write` running `litespec hook post-edit`, and a `Stop` entry running `litespec hook pre-stop`. Existing settings are kept: the command adds only the entries that are missing and never removes or rewrites an entry it did not write. When the hook entries already match, the file is left byte for byte as it was. A settings file the command cannot parse stops the run with exit 1: the command reports the file and leaves it, and every other file, unchanged. The `sync` subcommand is required: bare `litespec agent`, with no subcommand or with only options, is a usage error with exit 2 and writes nothing.

With `--check` the command writes nothing, lists each file it would write, rewrite, or delete, and exits 1 when any would change.

When the project drops a stack, the command deletes the generated rule files of that stack's area that no longer apply; a file without the sync marker is never deleted. A stale agent context is the defect this command removes: run it after changing the stacks or the extensions, and `model check` reports a drifted agent file the same way it reports any other drifted generated file.

## Arguments

None.

## Options

| Option | Default | Effect |
|:---|:---|:---|
| `--root <consumer>` | the working directory | The folder to start from. The command uses the first folder at or above it that holds `.litespec/project.yaml`. |
| `--check` | off | Writes nothing, lists each file that would change, and exits 1 when any would. |
| `--help` | off | Prints the usage text and exits 0. |

## Exit Codes

| Code | Meaning |
|:--|:--|
| `0` | The files are written, or `--check` found every file current. |
| `1` | A file would change with `--check`, or a file cannot be read or written. |
| `2` | The arguments are wrong, or the root, the project file, or the carried release cannot be read. |

## Examples

Write the agent files from the selected stacks:

```bash
litespec agent sync --root ../consumer
```

List the files that would change, without writing:

```bash
litespec agent sync --root ../consumer --check
```

## Underneath

The command reads the provisions from the generated `docs/reference/provisions.json` in the carried release, the same catalog `litespec rules` reads, and keeps only the provisions the consumer's stacks, shape, and selected extensions apply. Each area holds its stack folder's provisions with the shared provisions that govern every stack: a page under a stack folder belongs to that stack's area alone, and a page outside every stack folder belongs to every area. The dotnet stack splits its provisions into three layer files: a page under `docs/packs/dotnet/domain.md` belongs to `dotnet-domain`, a page under `docs/packs/dotnet/application.md` belongs to `dotnet-application`, and every other dotnet page belongs to `dotnet-infrastructure`.

The area globs come from the consumer declaration: the module, WebApi, worker, kernel, and platform roots for a backend stack, and each declared frontend whose platform matches the stack id for a frontend stack, with the stack's conventional folder when no declared frontend matches; a frontend of another platform never scopes the area. The dotnet layer files use fixed layer folders instead: `dotnet-domain` scopes to `**/Domain/**` and `**/Rulebooks/**`, `dotnet-application` scopes to `**/Application/**` and `**/ReadModels/**`, and `dotnet-infrastructure` scopes to `**/Infrastructure/**`, `**/Ports/**`, `**/WebApi/**`, `**/Mcp/**`, and `**/Contracts/**`. Each layer file keeps one line per provision and stays under 40 lines, listing the remaining count when the provisions do not fit.

The design skill copies come from the `templates/skill/litespec-domain-design/SKILL.md`, `templates/skill/litespec-application-design/SKILL.md`, and `templates/skill/litespec-svelte-design/SKILL.md` templates in the carried release, stamped with the release version. The brand voice comes from the `brand:` block of `.litespec/product.yaml`; when the product declares none, the file states the universal baseline instead.

Nothing beneath this command is separately runnable.
