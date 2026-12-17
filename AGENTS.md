# LiteSpec Agent Protocol

Read this file before you change the LiteSpec repository or a consumer application. It summarizes the provisions that govern agent work. Each section ends with the provisions it draws on, and the provision wins wherever this file is shorter.

## What LiteSpec Covers

LiteSpec 7.0.0 is the contract for one bounded-context business application. A project names one size (small or large), one shape (server or client-only), and its stacks. A server project names one backend stack, and each frontend names one stack. The project claims its record layers in `layers`: intent and behavior, and implementation and proof, which each take `litespec` or `own`.

A stack is a folder with a `stack.md` page: `docs/packs/dotnet/` and `docs/packs/svelte/`. Selecting a stack applies its folder, every folder above it, and their subfolders that hold no stack. An extension applies only when the project selects it.

`litespec.manifest.yaml` lists the stacks, shapes, extensions and pinned versions. Structured LiteSpec data is YAML, and so is every record file a consumer writes; explanation files are Markdown. `docs/README.md` is the human index. A provision ID is `litespec/<page>#<slug>` as its `**ID:**` line states it, and `docs/reference/provisions.md` lists them all.

Sources: `litespec/core/scope#keep-one-bounded-context`, `litespec/core/scope#select-a-size-a-shape-and-stacks`, `litespec/core/stacks#apply-the-complete-stack`, `litespec/core/scope#select-conditional-extensions-explicitly`, `litespec/core/scope#claim-the-record-layers-the-project-uses`, `litespec/core/scope#write-every-hand-written-litespec-file-in-yaml`, `litespec/core/authoring#use-the-declared-identifier-grammar`.

## Principles

LiteSpec stays clean, plain, straightforward and consistent. Every change keeps it that way.

1. **Consistent.** Things of one kind look and work the same everywhere. When you change a shape, change every instance in the same change, and make `litespec-maintain validate` enforce it so it cannot drift back.
2. **Named from the intent.** Name each thing for what it really does, from the record or page above it, and carry that one name through every layer below. (`litespec/core/principles#take-every-name-from-the-intent-above-it`)
3. **Clean.** Each fact has one source of truth. Judgments are computed by a tool, never typed. Remove what no longer earns its place instead of keeping it beside its replacement. (`litespec/core/principles#keep-one-authored-source`)
4. **Plain.** No filler, hedging, marketing or history. Do not mark a rule as checked unless a tool checks it, do not leave placeholders, and do not keep compatibility shims between LiteSpec releases.
5. **Straightforward.** The rule comes first, then the reason, then one concrete example from the Claimwick expense product or the library product.
6. **Readable cold.** Every page, record and book page stands alone for a reader who arrives from a link. Records hold every fact; explanation files restate them for people. (`litespec/core/writing#write-human-docs-for-the-cold-reader`, `litespec/core/model#state-what-a-reader-needs-on-the-record-and-check-each-copy`, `litespec/core/model#keep-the-whole-specification-in-the-records`)
7. **The product, not the company.** LiteSpec specifies the application: behavior it performs, data it holds and limits it enforces. Running the company stays out; it enters only as a constraint or as dated research.
8. **Completion is computed.** The model computes how much of a thing exists and is proven from code, tests and passing scenarios. Nobody types it.
9. **Guidance states its strength.** Every provision says whether it is required, a default or advisory, and where it applies.
10. **Tools stay small.** A command, check, generated file or package exists because the owner approved it. Remove it when nothing uses it.
11. **A Green Proof Layer Guarantees the Spec.** A passing suite mechanically guarantees the built product satisfies the specification, never merely that agent-authored code agrees with agent-authored assertions. Proof runs on four planes (Domain, Integration, HTTP Contract, Live), takes expected values from the oracle above the code, and stays fast within host CPU and memory. No skipped outbox delivery, stubbed own repository or handler, constant tautology, read-only probe for a mutating command, or prose-only rule citation satisfies a proof gate. (`litespec/core/principles#guarantee-the-spec-with-a-green-proof-layer`, `litespec/core/principles#separate-the-author-from-the-oracle`, `litespec/core/principles#bound-proof-execution-to-the-host`, `litespec/quality/testing#guarantee-the-spec-with-a-green-proof-layer`, `litespec/quality/testing#separate-the-author-from-the-oracle`, `litespec/quality/testing#bound-proof-execution-to-the-host`)
12. **Generate Everything the Records Determine.** Every code artifact whose shape the records fully determine is continuously generated and drift-checked by `litespec sync` or compile-time generation, never hand-written or left to drift after one scaffold. Hand-written files hold only business behavior, non-trivial queries or projections, external wire translation, and host composition. (`litespec/core/principles#generate-everything-the-records-determine`)
13. **Enforce Every Claimed Layer to Equal Depth.** Every claimed layer (Domain, Application, Infrastructure, Transport, Frontend Code, and Proof) enforces placement and layer invariants mechanically, and folder order or visual styling never substitutes for persistence, contract, client-data, or runtime behavior checks. (`litespec/core/principles#enforce-every-claimed-layer-to-equal-depth`)
14. **Close the Proof Loop Across Every Stack and Boundary.** Every stack and boundary that executes business behavior proves its behavior against record-derived oracles with executable checks for both the act and the persisted or rendered outcome, covering backend domain, persistence, HTTP transport, background delivery, and frontend client logic. (`litespec/core/principles#close-the-proof-loop-across-every-stack-and-boundary`)

## Designing LiteSpec

Read the [design rules](docs/core/designing.md) before you add or change a record type, a field, a folder, an explanation section, a check or a command.

1. **One thing per record.** A second thing with its own refusal, value, dates or proof is a second record. (`litespec/core/designing#hold-one-thing-in-each-record`)
2. **A record with its own reasoning gets its own folder.** It lives at `<name>/<name>.yaml` with `<name>.md` beside it. Only closed lists with no reasoning per entry stay as entries: permissions, refusals, entry points, results, scenarios and cast entries. (`litespec/core/designing#give-a-record-with-its-own-reasoning-its-own-folder`)
3. **Shape a type for its next field.** Adding a field or a section changes one record's file, never a whole set. (`litespec/core/designing#shape-each-record-type-for-its-next-field`)
4. **One home for each fact.** Every other appearance is computed, or a copy held to its source by a check. Facts a reader or tool needs are fields, never prose. (`litespec/core/principles#keep-one-authored-source`, `litespec/core/model#state-what-a-reader-needs-on-the-record-and-check-each-copy`, `litespec/core/model#keep-the-whole-specification-in-the-records`)
5. **One parent, one reason.** The folder comes from the record's content and the link field from its reason. Links sit on the record that points, and the model computes the inverse. (`litespec/core/model#place-a-record-by-its-content-and-link-it-by-its-reason`, `litespec/core/model#write-links-on-the-record-that-points`)
6. **Values that vary live in data.** Rates, thresholds and deadlines go in dated rule tables that rules cite. (`litespec/core/domain-model#cite-varying-values-from-rule-tables`)
7. **Every type, field and value has a reader.** That reader is a check, the book, a command or a citing record. Remove a shape when its last reader goes. (`litespec/core/designing#give-every-type-field-and-value-a-reader`)
8. **Checks match their certainty.** The schema holds shape and the model check holds the graph. Add a check only where it is cheap and sure; otherwise the provision is reviewed. Broken links, contracts and naming block; prose quality is reviewed through `litespec model review`. (`litespec/core/model#keep-shape-rules-in-the-schema`, `litespec/core/model#mark-every-check-with-its-level`)
9. **Ship a record type complete.** In the same change, add the schema definition, its home and its explanation sections, its link phrases and field-table rows, its template, its book placement, the checks that read it, and the pages that teach it. (`litespec/core/designing#deliver-each-record-type-complete`)
10. **Change a shape everywhere at once.** Change the tools, templates, fixtures and pages in one change, with no compatibility path. Add a validator so the old shape cannot return. (`litespec/core/designing#change-every-instance-of-a-shape-in-one-change`, `litespec/core/authoring#exclude-cross-release-compatibility-work`)
11. **A consumer's request is evidence of a need, not a design.** Check the rule against products unlike that consumer. (`litespec/core/maintaining#derive-a-general-rule-from-a-consumer-need`)
12. **Keep Generators, Templates, and Analyzers on One Contract.** Every artifact from `litespec init --bootstrap`, `litespec scaffold`, and `litespec sync` compiles and passes every analyzer, ESLint rule, and `litespec model check` with zero silent exemptions across stack options, and each analyzer carries a meta-test on the emitted shape. (`litespec/core/designing#keep-generators-templates-and-analyzers-on-one-contract`)
13. **Check Resolved Semantics and Fail Loudly on Unknown Shapes.** Blocking checks inspect resolved symbols, types, and AST structure instead of raw substring scans, and an unclassifiable file inside a claimed root raises a blocking finding instead of resolving to `None`. (`litespec/core/designing#check-resolved-semantics-and-fail-loudly-on-unknown-shapes`)
14. **Automate Every Deterministic Step from Init to Release Gate.** Deterministic workflows (bootstrap sync activation, OpenAPI regeneration, mechanical diagnostic fixes, and mechanical release upgrades) run through one CLI command, reserving agent and owner effort for Intent, Domain behavior, UX judgment, and release approval. (`litespec/core/designing#automate-every-deterministic-step-from-init-to-release-gate`)

Treat each rule as binding at its stated strength. When a task needs a departure, state it in the decision record, naming the provision and the reason (`litespec/core/designing#state-each-deviation-from-a-design-rule`). When the same rule has been set aside twice, propose an amendment to the design page instead of a third exception (`litespec/core/designing#update-a-design-rule-that-keeps-bending`).

## Spec Gaps

When an agent reports that LiteSpec cannot express a concept, model the concept as a record type, a field, or a provision before the consumer writes more code around it, and cite the gap in the change. (`litespec/core/maintaining#model-a-reported-spec-gap-before-more-code`)

A check that keeps forcing an awkward shape is a design defect in LiteSpec, not a consumer workaround. Fix the check, the record type, or the provision so the domain has a home, and check the rule against products unlike the one that reported it. (`litespec/core/maintaining#derive-a-general-rule-from-a-consumer-need`, `litespec/core/agent#raise-a-spec-gap-instead-of-bending-the-code`)

Sources: `litespec/core/maintaining#model-a-reported-spec-gap-before-more-code`, `litespec/core/agent#raise-a-spec-gap-instead-of-bending-the-code`

## Serving Many Consumers

LiteSpec serves many projects, so never name a consumer project in it. Keep every consumer's domain vocabulary, records, flows, figures, people, and products out of every page, provision, example, test fixture, template, decision, changelog entry, and tool message. Draw examples only from the Claimwick expense product or the library product. When one consumer's need prompts a change, state the general need, check the rule against products unlike that consumer, and apply it only where it makes sense across them. A need that holds for one consumer alone stays in that consumer as a project convention or waiver, not in LiteSpec.

Sources: `litespec/core/maintaining#keep-consumers-out-of-litespec`, `litespec/core/maintaining#derive-a-general-rule-from-a-consumer-need`.

## Which Repository You Are In

| Repository | You change | You run |
|:---|:---|:---|
| LiteSpec | The standard (`docs/`, `schemas/`, `templates/`, the manifest), the CLI in `apps/cli/`, the shared rule library in `apps/model/`, the analyzers in `apps/analyzers/`, the maintainer tool in `apps/maintain/`, the UI Registry Preview in `apps/registry/`, the ESLint plugin in `apps/eslint-plugin/`, and the site in `apps/site/` | `litespec-maintain validate`, `litespec-maintain provisions`, `litespec-maintain changelog`, `litespec-maintain publish-local`, the tests |
| A consumer | Its records, code, tests and contracts, against the LiteSpec release its local `litespec` tool carries | `litespec model check`, `litespec verify`, `litespec rules`, `litespec book`, and the gates its CI selects |

In this repository, run the CLI with `dotnet run --project apps/cli/src/LiteSpec.Cli -- <command>`. The [command index](docs/tools/README.md) shows how to run it from a consumer. Run the maintainer tool with `dotnet run --project apps/maintain/src/LiteSpec.Maintain -- <command>`; its commands are `validate`, `provisions`, `changelog` and `publish-local`. Use `publish-local` to hand a consumer the current branch's CLI and analyzers through a local feed. With `--from-ci <run>`, it pins the consumer to the `release/*` build CI published to GitHub Packages instead of packing locally.

## Loading Context

In a consumer:

1. Read the consumer's `AGENTS.md` and `.litespec/project.yaml`.
2. Prefer the warm model service over repeated shell calls: start `litespec serve` once per session and use its five tools (`litespec_task_packet` for the packet before an edit, `litespec_check` for the open findings on touched paths, `litespec_impact` before renaming a record, `litespec_verify_slice` after changing a use case, `litespec_plan_waves` for listing parallel slices before spawning workers). Without the service, find the records with `litespec model query <id>`, then read the YAML record files themselves, which hold the whole specification, and their explanation files when you need the context they add.
3. Before you generate files or change a public boundary, read the full standards pages those records cite. Write new code with `litespec scaffold <use-case-id>`, which never overwrites an existing file, and derived data with `litespec sync`.
4. Before you edit inside an extension's boundary, read the extension.
5. Then look at neighboring files and follow a local pattern that complies.

In this repository, read the [authoring standard](docs/core/authoring.md) and the whole page you are changing first.

Do not load conventions the task does not touch, or extensions the project has not selected.

Sources: `litespec/core/agent#select-task-context`, `litespec/core/agent#read-the-full-record-before-changing-a-boundary`, `litespec/core/agent#load-applicable-extensions`, `litespec/core/agent#inspect-local-examples-after-standards`, `litespec/core/model#keep-the-whole-specification-in-the-records`, `litespec/core/writing#write-human-docs-for-the-cold-reader`.

## Precedence

When guidance overlaps, apply it in this order: a project waiver, a selected extension's replacement, a deeper page, then a shallower page. A waiver names the provisions it covers and carries a reason and a scope. A project never edits a provision to depart from it.

Between a record and its explanation file, the record wins; a disagreement is a defect in the explanation.

If two requirements conflict and nothing above decides, stop. Quote both provision IDs and their paths, and ask for a decision.

Sources: `litespec/core/agent#apply-guidance-precedence`, `litespec/core/agent#stop-on-unresolved-conflict`, `litespec/core/scopes#set-a-rule-aside-only-through-a-recorded-waiver`, `litespec/core/model#keep-the-whole-specification-in-the-records`, `litespec/core/writing#write-human-docs-for-the-cold-reader`.

## Placing Records

A record's folder says where its content belongs, and a link field says why the record exists. Nest a record under another record only when its whole content lies within that record. A record whose content spans several records sits at the lowest node that holds all of it and names the record it exists for in a link field: a feature stands in the folder of the problem it answers and names the goal it advances in `advances`, and a flow sits under the product and names its goal in `serves`, its problem in `solves`, or its constraint in `basedOn`.

Apply this when you add a record type, give a type a new parent or home in the Placement Table, or choose between the homes a type allows. A folder chosen for the reason a record exists, rather than for its content, is the defect.

Sources: `litespec/core/model#place-a-record-by-its-content-and-link-it-by-its-reason`, `litespec/core/model#give-every-record-one-parent`, `litespec/core/model#write-links-on-the-record-that-points`, `litespec/core/model#place-child-records-in-typed-folders`.

## Making a Change

1. Confirm the scope of the request and which repositories it touches.
2. Read `git status` and leave unrelated work alone.
3. Check the manifest before you change a dependency. Add a package only with owner approval.
4. Run `litespec agent sync` when the project file or the release changes, and `litespec rules <path>` before editing a file.
5. Change the record files, explanation files, code, tests, contracts and operations that belong together in one change.
6. Keep your working files under `.agents/`.

Do not add a package the owner has not approved, a schema migration, an authentication change, a public break or an external side effect without an explicit task request; an authorized structural or UX rewrite updates records, contracts, routes and proving tests together.

Sources: `litespec/core/agent#make-coherent-scoped-changes`, `litespec/core/agent#inspect-existing-work-before-editing`, `litespec/workspace/dependencies#approve-new-packages-explicitly`, `litespec/core/system#update-records-with-behavior`, `litespec/core/agent#keep-agent-working-files-under-agents`, `litespec/core/agent#restrict-unapproved-side-effects`, `litespec/core/agent#load-applicable-provisions-before-editing`.

## Writing

Write every page, example, template, README and tool message by the [LiteSpec writing and tone guidelines](WRITING.md): plainspoken technical writing, a lead paragraph, claims at their real strength, and normative meaning preserved. Records follow the [writing standard](docs/core/writing.md). Records hold every fact; explanation files restate them for people (`litespec/core/model#keep-the-whole-specification-in-the-records`, `litespec/core/writing#write-human-docs-for-the-cold-reader`). The [authoring standard](docs/core/authoring.md) states what the validators check on LiteSpec's own pages: ASCII only, one term per concept, Title Case on every heading, and nothing about earlier releases. The [Project Model](docs/core/model.md) and [Record Language](docs/core/language.md) pages state the rules a consumer's YAML record files follow.

Each page uses the sections of its page style. A Standard states one testable obligation. Every provision states its strength and where it applies, and has the same layout, in this order:

```markdown
### Build Pages from Locked Primitives

**ID:** `litespec/packs/svelte/ui-package#build-pages-from-locked-primitives`

**Strength:** required

**Statement:** ...

**Rationale:** ...

**Example:** ...

**Reviewed for:** ...   (or Checked by: the command, the finding code and the scope)
```

The ID line holds the ID the heading derives, and the Strength line states `required`, `default` or `advisory`. A Standard is `required` or `advisory`; a Convention or a pattern is `default`. `litespec-maintain provisions` writes the index from these lines. When you rename a provision, replace every citation of the old ID in the same change.

Sources: `litespec/core/authoring#keep-authored-prose-ascii-safe`, `litespec/core/authoring#use-one-normative-vocabulary`, `litespec/core/authoring#use-one-term-for-one-concept`, `litespec/core/authoring#use-controlled-capitalization`, `litespec/core/authoring#use-the-declared-page-contract`, `litespec/core/authoring#keep-each-standard-to-one-obligation`, `litespec/core/authoring#place-the-id-under-every-provision-heading`, `litespec/core/authoring#regenerate-the-provision-index`, `litespec/core/principles#state-the-strength-of-every-provision`, `litespec/core/maintaining#replace-every-citation-on-a-rename`, `litespec/core/model#keep-the-whole-specification-in-the-records`, `litespec/core/writing#write-human-docs-for-the-cold-reader`, `litespec/core/language#read-each-field-name-in-its-record-type`.

## Releases

Each LiteSpec release is a complete contract. Do not add compatibility, migration, deprecation or alias work between LiteSpec releases, and keep no history-specific paths, IDs or transition checks. That rule covers LiteSpec's own releases only: a consumer product's API compatibility, migration and rollback provisions still apply.

The highest git tag is the current release. The manifest, `CHANGELOG.md` and the consumer template carry the release being prepared, and tagging it makes it current. A consumer keeps a pinned release for as long as it wants and records it in `reviewedLiteSpecVersion` within `.litespec/project.yaml`.

Sources: `litespec/core/authoring#publish-each-release-as-a-complete-contract`, `litespec/core/authoring#exclude-cross-release-compatibility-work`, `litespec/core/authoring#exclude-historical-transition-material`, `litespec/core/maintaining#publish-a-litespec-release-from-a-tag`, `litespec/core/authoring#record-the-reviewed-litespec-release`.

## High-Risk Boundaries

Read the full provision before you apply any of these:

- Use the Kernel, the Platform, and one project per module, with one folder per use case inside each layer that serves it. (`litespec/packs/dotnet/architecture#separate-the-kernel-the-platform-and-the-modules`)
- Put a type that is not a use case's own model in the lowest folder that holds every consumer naming it, and give each use case its own messages, results and transport models. (`litespec/core/backend-architecture#place-a-type-at-the-lowest-folder-that-holds-its-consumers`, `litespec/core/backend-architecture#give-each-use-case-its-own-models`)
- Keep Domain free of persistence, web, mediator, logging and dependency injection. (`litespec/core/backend-architecture#point-dependencies-inward`)
- Model each aggregate lifecycle with an abstract state and sealed state records. (`litespec/packs/dotnet/domain#model-every-aggregate-lifecycle-with-state-records`)
- Model each closed set in Domain as a record hierarchy instead of an enum. (`litespec/packs/dotnet/domain#model-every-closed-set-of-domain-values-without-enums`)
- Give each architecture layer its own messages, results and transport models. (`litespec/core/backend-architecture#own-each-layers-contract-types`)
- Give each rejected Domain rule its own exception type and stable refusal code. (`litespec/packs/dotnet/domain#reject-business-violations-with-domain-exceptions`)
- Organize code by module, aggregate and use case, with one folder per use case inside each of `Application/`, `WebApi/` and `Infrastructure`, place each reaction in `Application/Reactions/On{Fact}/` named for the fact it answers, and each job in `Application/Jobs/{Job}/`. (`litespec/core/backend-architecture#organize-code-by-module-aggregate-and-use-case`, `litespec/workspace/naming#place-each-trigger-with-what-it-runs`)
- Write commands through repositories, send no message from a handler, and commit once in the command pipeline. (`litespec/core/backend-application#keep-command-handlers-to-load-call-and-stage`, `litespec/core/backend-persistence#commit-each-command-pipeline-once`)
- Publish integration events only from the domain events they translate, never from user code. (`litespec/core/backend-application#stage-declared-module-and-integration-events-in-the-commit`)
- Read another module's state through the module's own read model, or ask one question through a decision port. (`litespec/core/backend-application#read-another-modules-state-through-a-read-model`, `litespec/core/backend-application#ask-another-module-one-question-through-a-decision-port`)
- Derive the actor from verified claims, and authorize each target from declared permissions. (`litespec/core/backend-application#enforce-target-authorization-in-the-pipeline`)
- Render each Svelte route as the one page template its generated screen contract names, and keep every route import inside its boundary. (`litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks`, `litespec/packs/svelte/ui-package#refuse-thin-wrappers-around-upstream-primitives`, `litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry`, `litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary`)

## User Interfaces

Each screen record names one job and one archetype, and each browser entry point declares its navigation. A route binds its screen contract from `screen-contracts.generated.ts`, renders through the shared frame with one `h1` per state, offers at most four commands outside a hub, and stays small. Money renders neutral and right-aligned with `tabular-nums`, row actions are decided per table (inline for up to two actions, a menu from three), a reversible removal offers Undo, and an irreversible command confirms through a dialog. Every route passes the static gates and the route health sweep, and changed routes go to an independent visual review of the rendered filmstrip.

Defer unrequested opportunistic polish during narrow fixes. When a frame, layout, or UI Registry item blocks requested UX, stress checks, or visual consistency, upgrade the shared UI Registry item in the same change and verify it across phone, tablet, and desktop widths in light and dark themes.

Sources: `litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point`, `litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands`, `litespec/core/ui-ia#read-dashboard-summaries-from-module-owned-queries`, `litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks`, `litespec/packs/svelte/ui-package#decide-row-actions-per-table`, `litespec/packs/svelte/components#undo-reversible-removals-and-confirm-irreversible-commands`, `litespec/core/ui-verification#run-route-health-on-every-route`, `litespec/core/ui-verification#render-cast-seeded-html-filmstrip`.

## UI Registry

Use one name everywhere: call the catalog the **UI Registry** (`registry/registry.json`, `registry/blocks/`, `litespec ui registry`), call each catalog entry a **UI Registry item** (specifically a shell, layout, block, component, or helper), and call `apps/registry/` the **UI Registry Preview**. Never call it "Block Registry", "Component Registry", or bare "Registry". The [UI Patterns](docs/core/ui-patterns.md) page states the screen and component patterns the UI Registry items implement.

Design every UI Registry item to stay stock-first on shadcn-svelte primitives with minimal custom CSS while giving consumers clean, typed adjustment points for real product needs: layout and chrome variants, density, composable slots and snippets, controlled and uncontrolled state, consumer-supplied localized labels and formatters, and a root `class` merge through `cn()`. Add no untested option: every consumer-adjustable prop, variant, slot, and edge state is part of the audit surface.

Every addition or change to a UI Registry item ships complete in one change:

1. **Source, manifest, and starter parity:** Update `registry/blocks/`, `registry/registry.json` (`dependencies`, `registryDependencies`, `target`, and the `meta` fields: the provenance fields `pattern`, `source` and `departures`, and the usage contract fields `whenToUse`, `whenNotToUse`, `regions`, `minContainerWidth`, `ownsChrome`, `headingPolicy`, `states` and `archetypes`, with `defaultTemplateFor` on a page template and `extension` on an extension item), any mirrored copy under `templates/bootstrap/dotnet-svelte/apps/web/src/lib/components/blocks/`, and the catalog table in `docs/packs/svelte/ui-package.md`. Keep zero consumer names, zero `<style>` elements, zero raw colors, zero `@sm:` container breakpoints, paired `overflow-x-auto overflow-y-hidden` (or focusable `role="region"`), and Svelte 5 reactive collections (`SvelteMap`, `SvelteSet`).
2. **UI Registry Preview coverage:** Add or update the demo in `apps/registry/src/lib/demos/` and register its loader in `apps/registry/src/lib/demos/index.ts` and `apps/registry/src/lib/catalog.ts`, exercising every supported variant, density, slot, empty/loading/error/refusal state, and long-text stress case.
3. **Unit tests:** Add positive, negative, and boundary Vitest cases in `apps/registry/` for every pure helper and state transition.
4. **Browser stress and accessibility checks:** Run `apps/registry/tests/component-stress.spec.ts` across narrow (390px), tablet (768px), and desktop (1280px+) viewports in light and dark themes, verifying zero console or page errors, zero horizontal page overflow, zero serious or critical axe-core violations, keyboard navigation and focus return, and interactive coverage of every configurable mode.
5. **Visual verification:** Inspect rendered screenshots of every new or changed UI Registry item in light and dark modes at narrow and desktop widths for alignment, border symmetry, truncation, touch target sizing, and spacing.

Sources: `litespec/packs/svelte/ui-package#deliver-each-ui-registry-item-complete`, `litespec/packs/svelte/ui-package#verify-every-registry-block-and-its-configurable-options`, `litespec/packs/svelte/ui-package#record-the-pattern-source-and-departures-of-each-ui-registry-item`, `litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source`, `litespec/packs/svelte/ui-package#solve-layout-with-stock-primitives-before-customizing`, `litespec/core/authoring#use-one-term-for-one-concept`.

## The Book

The book is the model made readable, so it follows LiteSpec and adds nothing of its own:

1. Outline it by the record layers (Intent, Behavior, Implementation, Proof) with the governance records beside them, and place each record under the record its folder and links name.
2. Label everything with a record type, a field name, a computed state, or a glossary term.
3. Explain each term with its glossary definition or its record type's question.
4. Show only statuses, counts, orders and findings that the builder or a check computes.
5. When the book needs a fact LiteSpec does not define, add it to LiteSpec first as a record field, a computed status or a check.
6. Link every record, code element, test and finding to its file and line.

Sources: `litespec/core/model#organize-the-book-by-the-record-layers`, `litespec/core/model#name-book-labels-with-litespec-terms`, `litespec/core/model#explain-the-book-from-litespec-definitions`, `litespec/core/model#show-only-computed-judgments-in-the-book`, `litespec/core/model#add-a-missing-fact-to-litespec-before-the-book-shows-it`, `litespec/core/model#point-every-book-entry-to-its-source`.

## Tests

Agents write most of this repository, so a test only counts when its expected value comes from somewhere the agent cannot bend: the specification, a fixed data contract, or what a user sees in the running product. Keep proof execution fast and bounded to host CPU and memory: clone a migrated template database (`Pooling=False` on SQLite, template clones on PostgreSQL), disable background processors in deterministic runs, isolate use-case tests to one hop, and drain the outbox deterministically instead of polling or sleeping.

- Prove a change by running the real thing: a smoke run of the CLI against an example project, and for the book and the site a browser check of the built pages that asserts what a reader sees after the change, by role and text, never by class names or markup.
- Never satisfy a proof gate without executing the claimed behavior: deliver the outbox where delivery is the claim, run own repositories and handlers for real, assert the ending the scenario states instead of a constant or a status alone, probe a mutating command with its declared mutating method on its declared route, and back every cited rule with an executable check.
- Write a unit test only where the expected value is a fixed contract: a parser or the data a second program reads, a security rule such as link sanitizing, or an invariant that holds for every input. Include one negative and one boundary case.
- Write the expected value from the specification or the contract before reading the implementation, and check that the test fails without the change.
- Never write a test that pins wording, markup or layout, and never a test that passes against both the old and the new code.
- Never edit, skip or loosen a failing test in the change that makes it fail. Report it instead, unless the specification it proves changed in the same change.
- The book client has no unit tests: svelte-check, the build and a browser check of a real book verify it.

Sources, read 2026-11-15: Playwright best practices (https://playwright.dev/docs/best-practices) on testing user-visible behavior; Martin Fowler and Ham Vocke, The Practical Test Pyramid (https://martinfowler.com/articles/practical-test-pyramid.html), on contract tests between programs; Kent C. Dodds, The Testing Trophy (https://kentcdodds.com/blog/the-testing-trophy-and-testing-classifications), on confidence per test; Google Testing Blog, Just Say No to More End-to-End Tests (https://testing.googleblog.com/2015/04/just-say-no-to-more-end-to-end-tests.html), on keeping end-to-end checks few because they are slow and flaky; freeCodeCamp, How to Make Your Coding Agent Check Its Work in the Browser (https://www.freecodecamp.org/news/how-to-make-your-coding-agent-check-its-work-in-the-browser/), on browser checks catching defects that green unit suites missed.

## Verification

In this repository, run these before a change is done:

```bash
dotnet build LiteSpec.slnx
dotnet test --project <test project> --filter-class "<namespace>.<class>"
dotnet run --project apps/maintain/src/LiteSpec.Maintain -- provisions --check
dotnet run --project apps/maintain/src/LiteSpec.Maintain -- validate
git diff --check
pnpm install --frozen-lockfile
pnpm --dir apps/cli/book check && pnpm --dir apps/cli/book build
pnpm --dir apps/cli/fe-reader check
pnpm --dir apps/eslint-plugin test
pnpm --dir apps/registry check && pnpm --dir apps/registry test:unit && pnpm --dir apps/registry build
pnpm --dir apps/site test && pnpm --dir apps/site build
```

When changing any UI Registry item, also run the Playwright stress and accessibility suite (`pnpm --dir apps/registry test:stress`), the page-gallery golden check (`pnpm --dir apps/registry test:goldens`), and visually inspect rendered screenshots in light and dark themes at narrow and desktop viewports.

`provisions --check` fails when the provision index is stale, so run `provisions` without `--check` to write it. The pnpm lines are the web jobs CI runs; a change that passes the .NET checks and fails them is not done.

The full .NET suite is heavy on memory, so let CI run it: push the branch and read the run. CI splits the suite by test class into ten parallel shards with `.github/scripts/test-shard.sh`. Locally, run the build and only the tests of the classes you changed, with `dotnet test --project <test project> --filter-class "<namespace>.<class>"`.

`litespec-maintain validate` checks schemas, manifest references, provision IDs, page contracts, links and verification marks.

In a consumer, run the gates that the job table in [continuous integration](docs/quality/ci.md) selects for each changed area, Playwright for the browser flows the change affects, and the checks of every selected extension.

Sources: `litespec/core/authoring#run-repeatable-authoring-checks`, `litespec/core/authoring#regenerate-the-provision-index`, `litespec/quality/ci#run-applicable-gates-on-every-pull-request`, `litespec/core/release#run-boundary-selected-checks`.

## Finishing

Compare what the change does with the active records. Report each exact command (`litespec model check`, `litespec verify`, `litespec hook pre-stop`), its result, what the evidence covers, and every check you skipped with the reason. Name the provisions `rules` returned and how each was judged.

Leave no placeholder implementation, `TODO` or untracked generated output.

Sources: `litespec/core/release#report-verification-exactly`, `litespec/core/system#deliver-one-complete-use-case`, `litespec/core/release#regenerate-application-contracts`, `litespec/core/agent#name-judged-provisions-in-the-completion-report`.

<!-- fuse:begin -->
## Fuse

This repository uses [Fuse](https://fuse.codes) to check .NET changes. Its hooks run on their own; these commands are for when you need them.

Day to day

- After each edit, the post-edit hook reports the compiler errors that edit introduced. Fix them before you move on.
- `fuse check` reports the errors the working tree has that HEAD does not, across the files a changed declaration reaches.
- `fuse check <paths>` checks only the changed files under the named files, directories or patterns and what they reach. `--brief` adds a repair packet to each error.
- `fuse check` names the changed non-C# files, which the repository's other gates cover.
- `fuse test` runs the tests your changes affect. `dotnet test` is rewritten to it, and `fuse test --all` runs every test.
- `fuse test --all --project <path>` and `fuse test --all --solution <path>` run every test in one project or solution.
- `fuse test` leaves out the test projects that need a container runtime when none answers. Start Docker or Podman to run them.
- `fuse build` replaces `dotnet build`: it prints only the errors, and waits for another agent's build instead of colliding with it.
- `fuse build <same arguments> --all-errors` replays every error from the finished build. `fuse build --changed` builds only the projects that own changed files and their dependents.
- After editing a `.csproj` file or `Directory.Packages.props`, run `dotnet restore` (or `fuse build`). Fuse never restores, and reloads once `obj/project.assets.json` updates.

Several agents

- Subagents with hooks are isolated automatically: each is told only the errors its own edits cause.
- A worker without hooks registers with `fuse session begin <name> --paths <paths...> --pid <pid>`, which the launcher runs for it.
- Check a worker with `fuse gate --session <name>`, list sessions with `fuse session list`, and end a worker with `fuse session end <name>`.
- A worker without hooks sets `FUSE_SESSION=<name>` before `fuse check`, `fuse test` or `fuse mcp`, so it is told only its own errors. A check that names files credits them to it.
- An orchestrator sets `FUSE_SESSION=judge` for its checks after workers finish.

Keeping it fast

- Read https://fuse.codes/docs/best-practices for keeping checks fast.
- Commit finished work so uncommitted files stay well under 500. Past 500 a check skips its kept answer.
- In tests, find the repository root with `[CallerFilePath]`, not by walking up from `AppContext.BaseDirectory`.
- Keep template and fixture projects out of the tree with `.fuseignore` or `.template.config`.
- `fuse status` shows the tree size, the sessions and memory.
- Run `fuse slim` before a heavy external build. Run `fuse stop` when the engine stops answering.
<!-- fuse:end -->
