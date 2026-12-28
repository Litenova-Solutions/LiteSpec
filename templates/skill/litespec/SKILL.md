---
name: litespec
description: Use when working in a repository that holds `.litespec/project.yaml`, for editing code, records, tests, or UI, for citing or looking up a LiteSpec provision, or for writing the completion report. Guides the agent through the LiteSpec task order, which reads the project agent protocol region, works through the warm model service, asks the project tool for the provisions that govern each file, and reports how each was judged.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# LiteSpec Skill

This skill guides an agent through work in a repository that follows LiteSpec, the contract for one bounded-context business application. It states the order of a task, not the rules themselves; the project's own tool and design skills state the rules. That order is: read the project's protocol, work through the warm model service, load the relevant design skill (`litespec-domain-design`, `litespec-application-design`, or `litespec-svelte-design`), verify with `dotnet build` and `litespec check`, and report how each check was judged.

Tool output and records outrank this skill: when it disagrees with `litespec serve`, `litespec record rules`, `litespec record query`, or a record, those win. This skill only points to them.

Below, `litespec` stands for the project's command form. Take the form (`dotnet litespec` or `litespec`) and the release from the generated region in the project's `AGENTS.md`, and use that form for every command.

## Before the Task

Read the generated region in the project's `AGENTS.md`. It names the release, the size, the shape, the stacks, the persistence binding (`postgresql` with `litepersist`), the three core commands, and the MCP tools. The path-scoped rule files in `.agents/rules/` and the design skills in `.agents/skills/` cover the files the task may touch.

Read `.litespec/project.yaml`, which states what the project claims: its size, shape, stacks, extensions, and layers.

Check `git status`, and leave unrelated work alone.

Prefer the warm model service over repeated shell calls. Start `litespec serve` once per session and call its five tools: `litespec_task_packet` for the packet before an edit, `litespec_check` for the open findings on touched paths, `litespec_impact` before renaming a record, `litespec_verify_slice` to verify one use case slice, and `litespec_explain_rule` to look up any executable Roslyn rule or CLI finding code. Each packet is capped at 40,000 characters (about 10,000 tokens), so read the packet rather than loading whole files around the target.

## During the Task

Read the packet for the target before editing it, and follow the record links the packet names before changing behavior they describe. Without the service, query the model directly:

```bash
litespec record query <record-id>
```

Search records by text with `litespec record query --search <text>`, list every record of a type with `litespec record query --list <type>`, and report the links between modules with `litespec record edges`.

Run `litespec record rules <path>` for each file before editing it. Read the pages `rules` cites first, then look at neighboring code and the canonical reference module. The path-scoped rule files `litespec sync` writes under `.agents/rules/` carry the judgment provisions for each stack; this skill does not restate them.

Read one provision in full when its statement alone does not settle the question:

```bash
litespec record rules <provision-id>
```

Stop when two provisions conflict and nothing decides between them. Quote both provision IDs and ask for a decision.

Build only what the specification states. Never delete, skip, or weaken a `LiteVerify` proof that verifies a scenario, and never change its expected values unless the scenario changed in the same change. If you believe a proof is wrong, report it instead of editing it.

Author Domain, Application, Options, LitePersist maps and repositories, vertical-slice WebApi endpoints, and `LiteVerify` suites cleanly following `litespec-domain-design` and `litespec-application-design`. Run `litespec sync` to format YAML records to 88 columns, refresh `.litespec/generated/litespec-model.json`, and sync `.agents/rules/` and `.agents/skills/`.

An authorized structural or UX redesign updates `.litespec/` records, contracts, code, and proving tests together in one change.

`references/commands.md` lists every command form.

## Before Reporting

Before reporting UI work done, run `litespec verify --ui` and the multi-viewport browser stress checks at phone, tablet, and desktop widths in light and dark themes, and visually inspect the rendered routes in the filmstrip or route health output.

Run the checks over the change set, where `<base>` names the commit the change starts from:

```bash
litespec check --since <base>
litespec hook pre-stop
```

`pre-stop` prints the blocking findings on the files changed since `HEAD` and exits 2 while any stands. With no changed files, or no blocking finding on them, it prints one line saying so and exits 0.

Narrow a check to one module with `litespec check --module <module>`; the exit code then follows that module's findings alone. Check only owned paths with `litespec check --only-paths <paths...>`. Every finding about a missing, unknown or unused link blocks, and planned Intent blocks in every run. Only a live waiver covers one.

Write the completion report in the shape that `references/report.md` states.

## References

- `references/commands.md`: every command form this skill names.
- `references/report.md`: the completion report shape.
