# Page Types and Screen Slots

A screen record names its page type and fills that page type's regions with data, and the packages and the generated routes make the layout true before any check judges it.

## Context

LiteSpec judged screens on paper through five records. The pattern catalog limited each pattern to a Default and two options, and a reader compared three answers at most. Composition stated required standards that applied to route files, with the wireframe carrying the structure. Surfaces were addressed as layers by role, four roles naming the whole stack. A rendered-page audit opened each route and reported ten codes. Jobs-first verification locked screens to six shapes with rendered-page proof.

Each record judged structure after the agent built it. Guidance the agent never met on a route file could not shape the screen it built. A missing assertion in a consumer suite passed as quietly as a full one. The token roles could not describe every stacked layer, and the screens that fit none of the six shapes had no data home.

## Options

LiteSpec compared 3 options. The table sets each against what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Define page types as data with screen slots, generated routes, packages, and a trimmed audit | One YAML file defines every page type, and the schema, the checks, the book, the package prop types, the docs tables, and the route generator read it. A rule a type, a generated file, or a package can make true is made true that way. | The definitions file, the package, the plugin, the generator, and the audit sensors all change in one change with no compatibility path. |
| Keep the pattern catalog with structure checks and the full rendered-page audit | No package to keep, and each product keeps its own layout judgment. | The faults repeat on every product, because guidance the agent never meets cannot shape the screen it builds, and detection keeps judging what construction could have made true. |
| Hand-write every route from package components with no page type data | No definitions file and no generator to keep. | Every screen repeats its layout by hand, no check ties a route to its screen record, and the same faults return route by route. |

## Decision

One file, `schemas/page-types.yaml`, defines every LiteSpec page type, with its JSON Schema in `schemas/page-types.schema.yaml`. Eleven page types cover the product jobs: five standard types with generated routes and six special types with hand-written routes. Each entry states `standard`, `generated`, `width`, `maxSections`, the one question in `job`, and the ordered `regions` with what each slot holds.

A screen record names its page type and fills that type's regions in `slots`. A screen states why it does not use a standard page type in `why`. A custom layout is declared on the screen in `custom` or once in the project file under `ui.pageTypes.custom`.

The `@litespec/ui-svelte` package ships the page types, the shell, the layout, the data, the field, the overlay, the value, and the chart parts. The `@litespec/eslint-plugin` package ships the five route rules with a recommended flat config. `litespec sync` writes the routes of the five standard page types from the screen records. The browser audit keeps only the checks a package cannot make true by construction.

## Consequences

The screen, the schema, the checks, the book, the package prop types, the docs tables, and the route generator read one definitions file, so a page type changes everywhere in one change. The eight slot findings tie each route to its screen record: `screen-slot-unknown`, `screen-slot-missing`, `screen-slot-unresolved`, `screen-slot-limit`, `screen-reason-missing`, `screen-reason-written`, `screen-custom-invalid`, and `route-page-type-drift`. The existing `screen-command-limit`, reachability, and dead-end checks read the slots where they read the removed fields.

The Claimwick expense list is a generated `ListPage` for scanning reports, with each row opening one `RecordPage`. The Claimwick expense decision is a hand-written `WorkPage` whose `why` states that approval and refusal are mutually exclusive branches with their own commands.

This decision replaces the five-record UI chain: the pattern-option limit, the checked-structure composition, the layer roles, the ten-code rendered-page audit, and the jobs-first locked types. It trims `decision/0089-specify-the-ui-as-a-blueprint` to brand, density, voice, refusal sentences, languages, and formats, and it takes the page type mechanics out of `decision/0129-job-first-ui-ia-disclosure-and-dashboards`, which keeps the jobs-derived structure. It supersedes `decision/0102-draw-platform-composites-with-native-elements`: dialogs, sheets, popovers, and tabs come from the shared package, which wraps the matching `bits-ui` primitive, so no product chooses between a native element and the baseline.

## Revisit Conditions

Reopen this when a product job fits no page type with evidence and no custom registration carries it, or when a fault ships that the package, the generated routes, and the trimmed audit all miss.
