# Work with Agents

An AI coding agent reads task context, changes files, and runs checks. It does its best work when the rules are written down and the checks run before review. Without that, it fills gaps from its training and from whichever files it happens to open.

This page shows how an agent finds the LiteSpec rules for a project, the order it follows on a task, and which decisions stay with your team. Read it before handing work to an agent, so the agent starts from project records instead of its own habits.

## Rules, Records, and Checks

Without LiteSpec, an agent takes architecture, naming, and testing from its training and from whichever files it happens to open. Two agents given the same request can produce two designs that both compile and both pass their tests. With LiteSpec, those choices are already made and written down, so the agent spends its effort on the work you asked for.

An agent gets three things:

- **Rules it can cite.** Every provision has an ID and a strength, so the agent cites exactly which rule a change follows; [Read the Standard](reading-the-standard.md#page-sections-and-provisions) shows what each part of a provision carries.
- **Records it can trust.** The records in git say what to build. The specification is closed: the agent builds what they state and nothing more.
- **Checks it can run.** `dotnet litespec check` and the CI gates tell the agent whether its change holds before review.

For example, an agent asked to add a receipt rule to Claimwick cites the requirement the rule fulfills, changes only the submit use case, and runs `litespec check` before reporting. The check confirms the change instead of the agent's word.

## Rule Sources

An agent finds the rules in two places: the installed tool and the published site. Both carry the same release your project pinned, so the agent reads one contract either way.

### The Installed Tool

Your project installs the `litespec` command line at the adopted release, as a local .NET tool or as the standalone binary. Either one carries its whole release: manifest, schemas, docs, and templates, so every check reads the same contract your team pinned.

Your project's `AGENTS.md` carries one generated block that names the release and its selection, and the agent reads only the pages a task touches. `litespec sync` owns that block and writes it under the marker `<!-- generated:litespec -->`. The block stays under 60 lines, and `litespec check` fails with an oversized agent-context finding when the whole `AGENTS.md` file exceeds 120 lines.

Before editing a file, the agent asks which provisions govern it:

```bash
dotnet litespec record rules apps/api/src/Modules/Claimwick.Spending/Application/Expenses/SubmitExpense/SubmitExpenseCommandHandler.cs
```

The command lists the provisions grouped by strength, as one-line statements, with your project's conventions and waivers merged in. When a statement is not enough, `--full` adds rationale and example.

### The Published Site

An agent that can fetch URLs reads the standard from litespec.dev instead of the installed tool. The selection index for the pinned release lists every page the selection applies, with a one-line description and a raw Markdown link for each. An agent reads the index, then fetches the few pages a task needs. Every page also exists as plain Markdown at the same path with an `.md` extension, such as `https://litespec.dev/7.0.0/backend/domain.md`.

When the file disagrees with `dotnet litespec record rules`, `dotnet litespec record query`, or a record, the tool output and the record win. Between a record and its explanation file, the record wins; a disagreement is a defect in the explanation.

## One Agent Context for Every Agent

Every agent reads the same `AGENTS.md` at the repository root. `litespec sync` writes one generated `<!-- generated:litespec -->` block in that file and one canonical `.agents/rules/` folder beside it. LiteSpec writes no per-agent entry files and no second rules folder. An agent that reads only nested `AGENTS.md` files reads the nearest one, which carries the same generated block.

`litespec check` reports drift when a hand edit changed the generated block, and fails with an oversized agent-context finding when the file grows past 120 lines. The fix is to run `litespec sync`, not to edit the block by hand.

## The MCP Tools

`litespec serve` keeps the project model warm and answers four tools over MCP: `litespec_task_packet` for the record, its links, its governing provisions, and its trace context; `litespec_check` for open findings, design smells, and screen gaps on the touched paths; `litespec_impact` for the blast radius and the wave partition before edits or renames; and `litespec_verify_slice` for a targeted build, test, and probe check of one slice. The [Serve](../tools/serve.md) page states the tools and their shapes.

An agent may use the command line instead of MCP. Both routes read the same model and report the same findings.

## The Agent Task Sequence

Adding new intent to a running project follows the one sequence under [New Intent in a Running Project](../core/agent.md#new-intent-in-a-running-project) on the agent page. That page states the only order; this page adds no other.

The diagram below shows that order, and where the agent stops for a person instead of deciding alone.

![The agent reads the project files, queries the records, reads the rules for its files, the standards pages the rules cite, extensions, and neighboring code, then changes, checks, and reports, and stops for a person when blocked.](../assets/diagrams/learn-agent-context.svg)

For example, an agent asked to change how expense reimbursement works starts with one query:

```bash
dotnet litespec record query use-case/spending.submit-expense
```

The answer prints the record with its links in both directions. The agent reads the requirement, the rule, and the results the use case touches, then the standards pages they cite, before it opens the handler. The generated block in your project's `AGENTS.md` tells the agent where the selection index lives.

When the identifier is unknown, the agent searches by words instead of guessing a path:

```bash
dotnet litespec record query --search "receipt threshold"
dotnet litespec record query --list use-case --module spending
dotnet litespec check --since HEAD
```

The first lists the records whose identifier, title, summary or statement holds the text, with an exact identifier match first. The second lists every use case of the spending module. The third checks the paths changed since a base reference, so one change set is checked on its own.

When two rules conflict and nothing decides between them, the agent stops and asks, quoting both rule IDs.

## Agent Decisions and the Closed Specification

An agent makes the decisions the standard has already made: where a type goes, how a lifecycle is modeled, how a refusal is reported, and which tests to write. It does not decide product policy, legal questions, or money. When the specification does not state what the work needs, the agent takes the gap to the owner or the backlog instead of answering it. It finishes by answering each judgment provision `record rules --since <base>` lists in its report.

The agent protects proofs. It does not delete, skip, or weaken a test that proves a scenario, and it does not change expected values unless the scenario changed in the same change. When a proving test fails or looks wrong, the agent stops and reports the mismatch instead of fitting the test to the code.

The agent treats UI decisions the same way. Each screen names one archetype from the closed archetype list and fills that archetype's regions in `slots`, and `litespec sync` generates the route from the mapped page template. It waits for the owner only when no listed archetype fits; in that case it stops and asks for a waiver or a decision record that names the deviation. If it sees a better archetype while working, it finishes on the recorded archetype and proposes the idea in its report instead of changing the decision.

## Next Steps

[Start a Consumer Repository](../tutorial/getting-started.md) walks through building and checking a first consumer. The [Guides overview](../guide/README.md) lists the how-to guides for work in a running project.
