# Core UI Patterns and Stack UI Registries

LiteSpec states eight behavioral pattern categories and seven multi-option decision guides once in Core, and each stack maps them to items in its stack-qualified UI Registry. Claimwick's expense list uses the Page Layouts and Data Display categories through the Svelte UI Registry, while a library catalogue uses the same categories under library product words.

## Context

A screen contract states a job, a route, an archetype, offered use cases, and states, and a route renders that contract with idiomatic components. The shared behaviors inside those routes recur in every stack: shell landmarks, one heading per state, table rows, filters, inputs, overlays, and feedback. The Svelte pack held the only statements of those behaviors, so a second stack would rename the same behaviors or let the invariants drift between packs.

Under [decision/0133-page-types-and-screen-slots](../0133-page-types-and-screen-slots/0133-page-types-and-screen-slots.md), screens keep slim typed contracts, products install upstream components plus minimal blocks, and no layout DSL exists. That decision sets Layer 2 as upstream components and minimal blocks for one web stack. It leaves open where the behavioral patterns behind those blocks live for other stacks, and how a product replaces Layer 2 with another UI library while keeping Layer 1 contracts and Layer 4 verification.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Formalize behavioral patterns and decision guides in Core and map them in each stack UI Registry | One shared vocabulary serves every stack, each pack keeps idiomatic editable source, and the opt-out replaces only the registry layer. | Core carries one more page, each pack carries a mapping table, and a new category obliges every pack to map it. |
| Keep pattern statements only in the Svelte pack | No new Core page and no mapping obligation for stacks that do not exist yet. | A second stack repeats the concepts under new names, invariants drift between packs, and no shared decision guides exist. |
| Revive a custom layout DSL with generated screen layouts | One generated layout per archetype and prescribed rendered geometry. | It contradicts the slim contracts in decision 0133, locks products into generated layout, and checks appearance instead of behavior and runtime health. |

## Decision

Formalize eight stack-agnostic behavioral pattern categories and seven multi-option decision guides in `docs/core/ui-patterns.md`. Name the catalog UI Registry, stack-qualified such as Svelte UI Registry, at `/<version>/ui-registry/` and through `litespec ui registry`. Keep Layer 2 replaceable through a project waiver while Layer 1 contracts and Layer 4 verification stay intact.

### Core Behavioral Patterns and Decision Guides

The [User Interface Patterns and Stack Registries page](../../../core/ui-patterns.md) carries the eight categories: Application Shells, Page Layouts, Data Display, Filters and Pagination, Input Controls, Overlays and Commands, Workflow and Feedback, and Headless Library. Each category states its behavioral and accessibility invariants and its narrow-screen reflow in stack-agnostic terms. Each stack pack maps the categories to its own idiomatic registry items, as the Svelte pack does in the [Svelte UI Registry](../../../packs/svelte/ui-package.md).

The same page carries seven decision guides in plain tables: create and edit surfaces, date entry, choice controls, destructive confirmations, home composition, table presentation and density, and settings navigation. Each guide states a default choice and the conditions for each supported alternative. A pack restates the default and alternatives beside its registry items, and a consumer-adjustable option ships with demo, test, and rendered evidence under the provision for zero untested options.

No custom wireframe or layout DSL returns. The page carries pattern categories, invariants, and decision tables in plain Markdown, and `archetype` stays the advisory intent value from decision 0133. A Claimwick mileage wizard and a library restricted-material request keep their step behavior on their screen records, and the Workflow and Feedback category states the progress and checklist invariants their routes render.

### UI Registry Naming

The catalog name is UI Registry, qualified by its stack where a reader needs the qualification, such as Svelte UI Registry. The published page sits at `/<version>/ui-registry/` and the command surface is `litespec ui registry`, with `litespec ui registry add <name>` copying editable source into a consumer. Backend registries publish contracts and packages, while a UI Registry publishes copy-in interface source for frontends, so the qualified name tells a reader which kind of registry a page or command names.

### Layer 2: Opt-Out Boundary

Layer 2 is cleanly decoupled from Layer 1 and Layer 4. Layer 1 holds the typed screen contracts and generated navigation, and Layer 4 holds route-health, `axe-core` accessibility, and journey verification. A consumer that uses another UI library or design system records a project waiver on the stack UI Registry provision. The waiver replaces Layer 2 only, and Layer 1 contracts, navigation generation, and Layer 4 verification stay intact for that consumer.

A library product that builds its catalogue with another component library records a waiver on the Svelte UI Registry provision. Its catalogue screen contract, generated navigation, route-health sweep, accessibility checks, and holds journey still run against the same records, because none of them read registry items.

## Consequences

The provisions `litespec/core/ui-patterns#map-stack-ui-registry-items-to-core-patterns`, `litespec/core/ui-patterns#document-defaults-and-alternatives-for-multi-option-patterns`, `litespec/core/ui-patterns#verify-every-ui-registry-option`, and `litespec/core/ui-patterns#keep-contracts-and-verification-independent-of-the-ui-registry` carry the mapping, the documented defaults, the shipped evidence, and the opt-out boundary. This decision extends and refines Layer 2 of `decision/0133-page-types-and-screen-slots`; it does not supersede that decision, and the advisory `archetype` values stay unchanged. Consumers copy registry source with `litespec ui registry add <name>` or record a waiver on the stack registry provision and keep Layer 1 contracts and Layer 4 verification.

Claimwick keeps its expense list contract, its page frame and data table items from the Svelte UI Registry, its approvals queue evidence, and its expense journey. Only the source of its interface items comes from the registry, and the contract and the verification tiers judge the same behavior either way.

## Revisit Conditions

Reopen this decision when a stack appears that cannot map its idiomatic items to the eight categories, when a recurring interface job fits no category, when evidence overturns a decision guide default, or when a waived registry loses a contract or verification check that Layer 1 or Layer 4 states.
