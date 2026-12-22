# Read the Standard

A project applies only the part of LiteSpec its selection names. A client-only project follows different pages than a server project, and a project with shape `records-only` has no code pages at all. Your project records its selection in `.litespec/project.yaml`: its size, shape, technology stacks, the record layers it declares, and the extensions it selects. That selection decides which pages apply.

## A Project's Selection

The selection is four choices, plus any extensions your project selects:

| Choice | Options | What it changes |
|:---|:---|:---|
| Size | `small` or `large` | Which record types the project keeps. A large project adds goals, problems, features, flows, and scenarios. |
| Shape | `server`, `client-only`, or `records-only` | Whether the project has its own backend, and whether it holds code at all. A client-only project lists no backend stack: the architecture, domain, and application pages still apply to its domain model, while the persistence, HTTP API, and API testing pages have no target. A `records-only` project holds records and no `apps/` source directory. |
| Stacks | One backend stack for a server project, and one stack per frontend | Which technology pages apply: `dotnet` for the backend, and `svelte` for a frontend. |
| Extensions | Any of the four surviving extensions, or none | Extra capabilities with their own rules: `delivery`, `ai-mcp`, `realtime`, and `public-surfaces`. |
| Layers | `intent`, `behavior`, `implementation`, `proof` | A factory project declares every layer as `litespec`. A `records-only` project is the one exception, as [Supported Scope](../core/scope.md#layer-claims) states. |

`litespec init --preset dotnet-svelte --size small` writes a first project file with a common selection. The [selection page](https://litespec.dev/select/) on the site fills in the same choices in a form and shows which pages apply.

A large server project with the dotnet and svelte stacks declares its selection in `.litespec/project.yaml`:

```yaml
schemaVersion: 2
project:
  name: example
size: large
shape: server
stacks:
  - dotnet
  - svelte
reviewedLiteSpecVersion: 7.0.0
layers:
  intent: litespec
  behavior: litespec
  implementation: litespec
  proof: litespec
selectedExtensions: []
```

That selection names size large, shape server, the dotnet and svelte stacks, no extensions, and every record layer under LiteSpec practice. It applies `packs/dotnet/` and `packs/svelte/`.

The project file holds the selection and little else. `refusals` names the codes the derived generic results carry, and `reviewedLiteSpecVersion` records the release the team reviewed. Every applicable sync target is derived from the selection by convention, so the file carries no `sync:` list. The [project file page](../reference/project-file.md) lists every field.

## The Page Arrangement

The folder a page sits in decides which projects apply it:

```text
docs/
  core/  workspace/  quality/   every project
  packs/
    dotnet/                     projects that select the dotnet stack
    svelte/                     projects that select the svelte stack
  ext/                          only the extensions a project selects
```

Selecting a stack applies its pack folder beside the Core pages. A server project with the dotnet and svelte stacks applies `core/`, `workspace/`, `quality/`, `packs/dotnet/`, and `packs/svelte/`, plus the extensions it selects. The Core pages state the principle, for example that pages compose shared components only. A pack page states how one stack follows it, for example which component library and which test runner.

The folders outside that map explain rather than govern. `learn/` holds these pages, `tutorial/` and `guide/` walk through tasks, `reference/` lists exact values, and `tools/` describes each command. The remaining folders serve those pages: the analyzer rules, the maintainer commands, LiteSpec's own records under `intent/`, and the diagrams under `assets/`.

## Page Sections and Provisions

A standards page carries the same sections every time:

- The lead says what the page covers, who applies it, and why it matters.
- Concepts, when present, explain the ideas the rules use.
- Standards holds the rules, each marked required or advisory.
- Conventions holds defaults your project may replace with its own.

Every rule on the page follows the same shape: a heading with its ID, strength, statement, and verification line, as the [Authoring Standard](../core/authoring.md) states. You cite a rule by its ID, for example when you record a waiver or when an agent names the rule it followed.

## Waivers from the Rules

Projects depart from the standard in expected ways, and each way has a home:

- **A waiver record** sets one provision or finding code aside for named records or exact paths, with its kind and its reason. A covered finding reports as covered instead of blocking, and an agent follows the waiver over the standard.
- **A project convention** is a standing rule every change follows, written in the provision shape under `.litespec/governance/conventions/`.
- **A departure from advice** needs no record. An advisory provision binds no project, so your team follows it with judgment.
- **An extension** can replace a baseline rule when your project selects it. The `realtime` extension, for example, states the rules for live updates that a project with no extension selected does not carry.

Every waiver states its kind and what it covers; [Waivers](../core/waivers.md) states the kinds and the fields each carries.

A decision chooses between options at one moment, and its `reopenedWhen` names what would reopen it. A convention states the rule that holds after, and its `Reviewed for` question names how a reviewer finds a breach. For example, a convention that confirms large payouts states which screens its payout rule governs, and its review question points at those screens.

A convention states a judgment rule, never a list of words: product language lives in the glossary, where the checks read it. Code cites a convention in a `follows` or `proves` mark as `<project>/conventions#<slug>`. For example, Claimwick's `claimwick/conventions#confirm-large-payouts` applies to `behavior/entry-points/claimwick-app/screens/*/*`, the screens its payout rule governs.

A convention's `Applies to` takes a path glob or the scope keys provisions use, such as `stack: dotnet; artifact: command-handler`. `record rules` reads conventions only from the conventions folder. The scope has to reach files: `litespec check` reports `convention-unreached` for a convention whose `Applies to` matches no file, folder, or record.

When guidance overlaps, the most specific source wins: your waiver or convention first, then a selected extension, then the deeper page, then the shallower one. `litespec record rules <path>` applies that order and shows the waiver in place of the original.

A project carries waivers under `.litespec/governance/waivers/`. An agent follows a live waiver over the standard until its expiry date.

## Screen Archetypes

Each screen names one `archetype` from the closed list on the [User Interface Screen Archetypes](../core/ui-page-types.md) page: `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, or `landing`. The archetype records the kind of job the screen serves and matches the screen's `job`; it selects no component, layout, width, or region. `litespec sync` maps each archetype to its generated page template by default. A screen whose job no listed archetype fits needs a waiver or a decision record that names the deviation, and its `job`, `offers`, `states`, and `leadsTo` carry the behavioral facts that choose and review it.

## Next

[Work with Agents](working-with-agents.md) shows how an agent uses the standard and the records together.
