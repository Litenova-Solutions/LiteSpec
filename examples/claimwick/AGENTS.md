# Claimwick Agent Context

<!-- generated:agent-sync -->
This project follows LiteSpec 7.0.0: size large, shape server, stacks dotnet, svelte, extensions none.
Layers: intent and behavior: litespec, implementation and proof: litespec.

Run these commands from the consumer root:
- `litespec rules <path>` before editing a file, and answer each judgment provision it returns.
- `litespec model check --only-paths <paths>` for the files you changed.
- `litespec agent sync --check` after changing the stacks or the extensions.

The path-scoped rules live in `.claude/rules/`, `.cursor/rules/` and `.github/instructions/`: open the file whose frontmatter paths cover the file you edit.
Record field rules for `.litespec/**/*.yaml` live in `.claude/rules/spec-writing.md`.
Route rules for the frontends live in `.claude/rules/ui-routes.md`.

Before adding, designing, or restructuring a Domain aggregate, value object hierarchy, domain service, or rulebook, read `.agents/skills/litespec-domain-design/SKILL.md`.
Before adding, designing, or restructuring an Application use case, handler, reaction, job, read model, endpoint, MCP tool, port, or persistence slice, read `.agents/skills/litespec-application-design/SKILL.md`.

Before adding, designing, or restructuring a Svelte route, screen composition, contract binding, query mutation, refusal mapping, or i18n dictionary, read `.agents/skills/litespec-svelte-design/SKILL.md`.
For Svelte 5 runes, snippets, Tailwind v4 theme tokens, the `shadcn-svelte` CLI, and `bits-ui` mechanics, install the official Tier A skills with `npx skills add sveltejs/ai-tools --skill svelte-code-writer` and `pnpm dlx skills add huntabyte/shadcn-svelte`.
Svelte UI uses stock `shadcn-svelte` primitives, established upstream templates (`sidebar-07`, `dashboard-01`), and one stable left-aligned shell frame width (`Sidebar.Inset`, capping form width on the inner body/card rather than jumping the page container): custom CSS, `<style>` blocks, and wrapper prop bags fight upstream updates, hide root causes, and cause cross-page drift, so start with stock defaults and introduce intentional layout composition, Tailwind tokens, or a shared UI Registry block only where a user job or a UX reference requires it, keeping zero `<style>` hacks, zero raw colors outside `app.css`, and zero thin prop-bag wrappers.
Before reporting UI work done, run multi-viewport browser stress checks at phone, tablet, and desktop widths in light and dark themes and visually inspect the rendered routes in the filmstrip or route health output.

Golden slices that show the intended shape:
- `docs/packs/dotnet/golden-slice.md`
- `docs/packs/svelte/golden-slice.md`

Between a record and its explanation file, the record wins.
<!-- /generated:agent-sync -->

<!-- generated:agent-protocol -->
When this file disagrees with `litespec rules`, `litespec model query` or a record, the tool output and the record win; this file only points to them. Between a record and its explanation file, the record wins; a disagreement is a defect in the explanation.

This project follows LiteSpec 7.0.0: size large, shape server, stacks dotnet, svelte, extensions none.
Layers: intent and behavior: litespec, implementation and proof: litespec.
Before a task, read the LiteSpec pages of this release at ~/AppData/Local/Temp/claude/s/897312558610/scratchpad/litespec-cli/docs and open only the pages the task touches.
Read this release only: never substitute another version when a page is missing.

Read `.litespec/project.yaml` before changing the project. (litespec/core/agent#select-task-context)

Follow one order on every task: start `litespec serve` or query the model for the records, run `litespec rules <path>` for each file to edit, read the pages `rules` cites, then read neighboring code. (litespec/core/agent#select-task-context, litespec/core/agent#load-applicable-provisions-before-editing, litespec/core/agent#inspect-local-examples-after-standards)

Let the record and the provisions decide the shape of new code; a neighbouring file is a pattern for style only, and when it contradicts the record, follow the record and report the neighbour. (litespec/core/agent#follow-the-record-not-the-neighbour)

Prefer the warm model service: `litespec_task_packet` before an edit, `litespec_check` on touched paths, `litespec_impact` before a rename, `litespec_verify_slice` after changing a use case. Without the service, `litespec model query <record-id>` returns one record with its links; `--search <text>` finds records and `--list <type>` lists every record of a type. (litespec/core/agent#select-task-context, litespec/core/model#keep-the-whole-specification-in-the-records)

Run `litespec rules <path>` before editing a file. (litespec/core/agent#load-applicable-provisions-before-editing)

Write new code with `litespec scaffold <use-case-id>` and derived data with `litespec sync`; never hand-write what either command owns. List parallel slices with `litespec plan-waves`, pending release changes with `litespec upgrade --check`, changed docs with `litespec docs review --since <base>`, and verify rendered routes with `litespec ui audit`.

Build only what the specification states, and take anything missing to the owner. (litespec/core/layers#implement-only-declared-behavior, litespec/core/layers#raise-open-needs-as-owner-questions-or-backlog-items) When a check, a record type, or a provision forces a shape the domain does not have, stop, name the missing concept, and raise it as an owner question or a backlog item instead of writing code around it. (litespec/core/agent#raise-a-spec-gap-instead-of-bending-the-code)

Weigh declared directions in `.litespec/intent/directions/` before changing a core model, stored document, contract, rulebook, or decision so future growth arrives as data or new records without building unrequested behavior or machinery; cite a kept-open direction in `basedOn`. (litespec/core/principles#weigh-declared-directions-on-core-changes, litespec/core/principles#keep-varying-facts-in-data-not-hardcoded-assumptions, litespec/core/intent#build-nothing-from-a-direction)

Never delete, skip, or weaken a test that proves a scenario, or change its expected values, unless the scenario changed in the same change; report a test you believe is wrong instead of editing it. (litespec/core/agent#protect-proofs-from-implementation-edits)

Declare every edge between use cases, reactions, jobs, notifications, module events, integration events, and external systems. An undeclared edge is the defect. (litespec/core/system#declare-every-edge-between-records)

Every finding about a missing, unknown or unused link blocks, and planned Intent blocks in every run; only a live waiver covers one. (litespec/core/model#mark-every-check-with-its-level)

A project waiver sets a Standard aside only when it names the provision ID, states its kind, and, for a gap, names the expiry date, the `exitWhen` and the closing records in `closedBy`. (litespec/core/agent#apply-guidance-precedence, litespec/core/waivers#state-the-kind-of-every-waiver, litespec/core/waivers#name-the-records-that-close-a-gap) An explicit project convention in `.litespec/governance/conventions/` can replace a baseline Convention when it cites the Convention's ID. (litespec/core/agent#apply-guidance-precedence)

An authorized structural or UX redesign updates `.litespec/` records, contracts, code, and proving tests together in one change. (litespec/core/agent#make-coherent-scoped-changes)

Before reporting UI work done, run multi-viewport browser stress checks at phone, tablet, and desktop widths in light and dark themes and visually inspect the rendered routes in the filmstrip or route health output. (litespec/core/ui-verification#run-route-health-on-every-route, litespec/core/ui-verification#render-cast-seeded-html-filmstrip)

Before reporting done, run the model check over the change set and `hook pre-stop`, and state in the completion report what ran, what each judged provision decided, and what stays red. (litespec/core/agent#exercise-changed-use-cases-through-the-running-stack, litespec/core/agent#check-your-own-change-before-handing-it-back)
<!-- /generated:agent-protocol -->

## Project Commands

This example holds no solution file, C# project file or package manifest, so its build and test gates have no command here. A consumer names its own in this section. The commands below run against the records and the code in this folder.

Run metadata and model checks for each changed record, source, or test. Run `dotnet litespec model check` and query the model again after the change, and report what stays red. (litespec/core/system#update-records-with-behavior, litespec/core/model#hold-every-record-file-and-frontmatter-block-to-the-schema)

Render each route as the page template its generated screen contract names, from copied registry blocks and inline upstream primitives, navigating through typed SvelteKit route ids. (litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks, litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary)

Reach each declared refusal in an evidence specification and assert it by its result's code. (litespec/frontend/testing#assert-each-declared-refusal-by-its-code)

Run `dotnet litespec model check` after changing UI configuration, the application stylesheet, or primitives. Run the route health suite after changing a route. (litespec/core/ui-verification#run-instant-static-gates, litespec/core/ui-verification#run-route-health-on-every-route)

Record a waiver before selecting another visual system or component base. (litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry)

Report every skipped check with its reason, and name the provisions `rules` returned and how each was judged. (litespec/core/release#report-verification-exactly)
