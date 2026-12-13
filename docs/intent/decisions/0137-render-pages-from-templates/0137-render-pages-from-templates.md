# Render Pages from Templates

The Svelte UI Registry gets one page template per screen archetype. A template takes a screen record's typed data, renders the standard items itself, and fixes the region order, the single command zone, the region states and the width, so two agents given the same record produce the same page. Claimwick's expense list and a library loan list both render through the same list template with different words and columns.

## Context

A screen record names one job and one archetype, and `litespec sync` emits a typed screen contract. A route is hand-written Svelte markup bound to that contract, and `litespec scaffold` writes the same starting route for every archetype. An audit of the 34 UI Registry items and of 45 design boards measured what that freedom produces:

- The page heading starts at 24, 80, 140 and 210 px on different boards, against the rule that requires one stable left-aligned frame.
- One list demo shows the same count five times; a dashboard demo states twelve pending items three times; a detail demo has two command zones.
- A table row is 53 px with expand and select controls and about 45 px without them.
- Totals add JavaScript floats, and a column is numeric by a boolean flag.
- Every defect passes every gate, because no check measures spacing roles, edges, repeated facts or command zones, and no check reads the screen record against the rendered page.

The records already carry what the page needs: field types including `money` with a sign convention, and the entry point's money and moment formats. No registry item reads them. Seven archetypes also have no fixture screen, so no reference route can be built for them.

## Options

LiteSpec compared 3 options.

| Option | Gains | Costs |
|:---|:---|:---|
| Templates per archetype render the standard items from typed record data, with layout primitives for custom pages, scoped spacing for density, and content and order checks | The template fixes order, command zone, states and width; the record's types and formats get a reader; a check can read the page against the record. | Eleven templates and a frame to build and keep; a product that fits none uses the custom archetype with waivers; the archetype stops being advisory only. |
| Layout primitives and a strict route class vocabulary only | Fewer new components; routes keep control of order. | A route with no classes can still repeat a fact, double a command zone or bury the queue, because slots accept any content. |
| Keep free-form routes and add checks and documentation | No API change for consumers. | Checks catch defects after the page exists and cannot say what it should hold. |

## Decision

Build one template per archetype that renders the standard items from the screen record, build five layout primitives for the custom archetype and for regions inside templates, carry density in a scoped `--spacing`, derive column kinds, money and controls from the record's field types and formats, and enforce the result with route lint rules, DOM checks, golden screenshots and a generation benchmark.

### The Eighteen Decisions

| Number | Decision | Direction adopted |
|:---|:---|:---|
| D1 | How routes arrange things | Templates render the standard items from typed data for the eleven archetypes with a template; layout primitives serve `custom` and the inside of regions. |
| D2 | Who owns chrome | Template regions own it; an item that owns a scroll container or an overlay owns its own. |
| D3 | Density | A scoped `--spacing` on `[data-density]`, with `default` and `compact`; touch is a minimum-target rule, not a third scale. |
| D4 | Route lint strictness | Warn first, then error once the starter, the fixtures and three benchmark runs show zero violations, inside 7.0.0. |
| D5 | Templates in 7.0.0 | All twelve archetypes: eleven templates and `custom`. |
| D6 | Frame width | The standard wins: the template owns the width, a route has no `width` option, and centered variants are removed. |
| D7 | New audit codes | Enforce the checks for the heading edge, text size, target size, offered commands without a control, and declared states the route cannot render; warn first on the rest and enforce all by the last phase. |
| D8 | Visual regression | 72 golden screenshots (12 templates in three states at two widths) and DOM checks for everything else. |
| D9 | Generation benchmark | Build it, baseline it before the work starts, and read five runs per archetype and fixture as a trend. |
| D10 | Scaffold emits templates | Yes, from a mapping table held as pack data; a lint rule keeps routes on their template. |
| D11 | Type-to-control | Controls derive from record types, choices and formats; option-count thresholds are `default` strength. |
| D12 | Brand theming | Color, radius and font only, through a contrast guard on text, status tones, borders and the focus ring; per-tenant runtime theming belongs to an extension. |
| D13 | Overlapping items | `date-picker` merges into `date-input` and `filter-bar` into `table-toolbar`, keeping every capability of both. |
| D14 | Earlier audit questions | Install Pagination, Item, Button Group and Native Select; no Drawer; keep the table helpers; break item APIs in 7.0.0; rewrite the contradicted standards; neutral money color; a 3:1 input border; pin 1.8.2; keep the `card-header` patch as a named exception; locales `en` and `nl`; attention first on the home page; keep the neutral status icon. |
| D15 | Pattern provenance | Three `meta` fields per item (`pattern`, `source`, `departures`); a tool checks they exist and carry a date; one independent review judges them; no expiry. |
| D16 | Verification program | Tiers T0 to T7: static, behavior, stress and accessibility, keyboard, composition, review, route against record, generation. A usability study and a yearly audit stay outside this work. |
| D17 | Review cadence | Items changed since the last release are reviewed each release. |
| D18 | Boards | The 45 boards stay as direction; system boards come first; built work is accepted against golden screenshots of real components and the DOM checks. |

The 7.0.0 text is edited in place: the release is unpublished, so no amendment, alias or migration path is written, and nothing is kept or removed because LiteSpec does not import it, since consumer usage is unknown.

## Consequences

- The provision that keeps the archetype non-rendering is rewritten. Core keeps the archetype stack-neutral, and each stack pack maps every archetype to its default template. The Page Frame, the Information Architecture and the UI Verification pages change with it.
- The six layouts become templates under new names, with no alias: `RichListLayout` becomes `ListPage`, `DetailPageLayout` becomes `DetailPage`, `DashboardLayout` becomes `HomePage`, `WizardPageLayout` becomes `WizardPage`, `SettingsPageLayout` becomes `SettingsPage`, and `MasterDetailLayout` becomes a variant of `DetailPage`.
- Every UI Registry item gains a usage contract in `registry.json` `meta`, and `litespec ui registry` lists it for the task packet.
- `litespec sync` emits column kinds and the entry point's formats into the screen contract, so the `formats` field gains its first reader.
- Claimwick's list returns `amount` as one `money` field and an expense gains a name, and the two fixtures together gain a screen for every archetype.
- `litespec ui audit` gains the DOM checks of the plan, and the ESLint plugin gains route and item rules.
- Items for pages a person reaches without signing in and for a check-in desk are owned by two Svelte extensions, `public-surfaces` and `check-in`, listed in the manifest with their `registryItems`. The optional extensions number seven: the five that apply to any stack and these two. A project installs their items only after it selects the extension.
- Everything ships in 7.0.0, and the tag waits for the exit criteria: every archetype has a golden route, route-level layout classes are zero, every new check is enforced with zero findings across the gallery and the fixtures, and a benchmark first-pass rate is recorded per archetype on both fixtures.

## Revisit Conditions

Reopen this decision when a product class needs a page that no template and no custom composition can express, when a rule is set aside twice by waiver, when a repeated spec-gap report names a missing archetype, or when the benchmark shows that templates raise the variance between agents.
