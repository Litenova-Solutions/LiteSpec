---
name: litespec
description: Use when working in a repository that holds `.litespec/project.yaml`, for editing code, records, tests, or UI, for looking up an executable LiteSpec rule (`LSxxxx` or CLI finding code), or for writing the completion report. Guides the agent through the LiteSpec task order using the project agent protocol region, warm MCP model service, design skills, and verification gates.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# LiteSpec Skill

This skill guides an agent through work in a repository that follows LiteSpec, the Rule-as-Code contract for one bounded-context business application. It states the order of a task, not the rules themselves; the project's CLI, Roslyn analyzers, and design skills own the rules. That order is: read the project protocol, work through the warm model service, load the matching design skill (`litespec-domain-design`, `litespec-application-design`, `litespec-webapi-design`, `litespec-verification-design`, or `litespec-svelte-design`), verify with `dotnet build`, `litespec check`, and `litespec verify`, and report exact commands and outcomes.

Tool output and records outrank this skill: when this skill disagrees with `litespec serve`, `litespec explain`, `litespec record rules`, `litespec record query`, or a YAML record, those win.

Below, `litespec` stands for the project's command form (`dotnet litespec` or `litespec`) recorded in the generated region of `AGENTS.md`. Use that form for every command.

## Before the Task

Read the generated region in the project's `AGENTS.md`. It names the release, size, shape, stacks, persistence binding (`postgresql` with `litepersist`), CLI commands, and MCP tools. The path-scoped rule files in `.agents/rules/` and design skills in `.agents/skills/` cover the files the task touches.

Read `.litespec/project.yaml`, which declares the project's size, shape, stacks, extensions, and claimed layers.

Check `git status` and leave unrelated work alone.

Prefer the warm model service over repeated shell calls. Start `litespec serve` once per session and call its five tools: `litespec_task_packet` before editing a target, `litespec_check` for open findings on touched paths, `litespec_impact` before renaming or changing a record, `litespec_verify_slice` to verify one use case slice, and `litespec_explain_rule` to look up any compiled Roslyn rule (`LSxxxx`) or CLI finding code. Each tool output is capped at 40,000 characters, so read the packet instead of loading unrelated files around the target.

## During the Task

Read the task packet before editing a target and follow the record links it names before changing behavior they describe. Without the MCP service, query the model directly:

```bash
litespec record query <record-id>
```

Search records by text with `litespec record query --search <text>`, list every record of a type with `litespec record query --list <type>`, and inspect cross-module edges with `litespec record edges`.

Run `litespec record rules <path>` before editing an unfamiliar area to see its owning architecture guide, design skill, project conventions, live waivers, and active compiled rules. Look up any Roslyn diagnostic (`LSxxxx`) or CLI finding code offline with:

```bash
litespec explain <rule-id>
```

Stop when two requirements or records conflict and nothing settles the question. Quote both IDs and ask for a decision.

Build only what the specification states. Never delete, skip, or weaken a `LiteVerify` proof that verifies a scenario, and never change its expected values unless the scenario changed in the same change. If a proof looks wrong, report it instead of weakening it.

Author Domain, Application, Options, LitePersist maps and repositories, vertical-slice WebApi endpoints, and `LiteVerify` suites cleanly following `litespec-domain-design`, `litespec-application-design`, `litespec-webapi-design`, and `litespec-verification-design`. Run `litespec sync` after YAML changes to format records at 88 columns, regenerate deterministic constants, and refresh `AGENTS.md`, `.agents/rules/`, and `.agents/skills/`.

### Aggregate Boundary Checkpoint

Before creating a new aggregate or adding any `*Kind`, `*Type`, `*Role`, or `*LegalForm` discriminator, verify the Five-Question Aggregate Split Gate and the Three-Tier VO Sharing Rule in `litespec-domain-design`, and record `states`, `invariants`, and `excludes` in `.litespec/.../aggregate.yaml`.

An authorized structural or UX redesign updates `.litespec/` records, contracts, code, and proving tests together in one change.

`references/commands.md` lists every command form.

## Before Reporting

Before reporting UI work done, run `litespec verify` and the multi-viewport browser checks at phone, tablet, and desktop widths in light and dark themes, and visually inspect the rendered routes.

Run the static gate and pre-stop hook over the change set, where `<base>` names the starting commit:

```bash
litespec check --since <base>
litespec hook pre-stop
```

`pre-stop` prints blocking findings on files changed since `HEAD` and exits 2 while any remain open. With no changed files or no blocking findings, it prints one summary line and exits 0.

Narrow a check to one module with `litespec check --module <module>`, or to owned paths with `litespec check --only-paths <paths...>`. Missing, unknown, or unused links block, and planned Intent blocks in every run unless covered by a live waiver.

Write the completion report in the shape `references/report.md` defines.

## References

- `references/commands.md`: every CLI command and MCP tool form.
- `references/report.md`: the completion report shape.
