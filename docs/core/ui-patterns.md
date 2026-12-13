# User Interface Patterns and Stack Registries

**Stack:** any
**Concern:** frontend-ui

LiteSpec states stack-agnostic behavioral patterns for user interfaces in Core, and each stack pack maps those patterns to copy-in items in its own UI Registry. The Svelte pack states that mapping for the [Svelte UI Registry](../packs/svelte/ui-package.md). A screen contract and a route stay the same when a product copies registry source, and they also stay the same when a product chooses another UI library.

This page gives every stack one shared pattern vocabulary and one set of multi-option decision guides. It also states the boundary where a consumer replaces a stack UI Registry: Layer 2 changes, while Layer 1 contracts and Layer 4 verification stay in place. The [information architecture page](ui-ia.md) states navigation and screen jobs, the [Screen Archetypes page](ui-page-types.md) states the advisory `archetype` values, and the [verification page](ui-verification.md) states route-health, accessibility, and journey checks.

## Concepts

### Behavioral Pattern Catalog

A behavioral pattern category names a recurring interface job in stack-agnostic terms: what the reader needs, which accessibility invariants hold, and how the surface reflows on a narrow screen. The eight categories below are the whole catalog. Each stack pack maps every category to idiomatic items in its own UI Registry, so a correction to an invariant lands in Core once and each pack restates only its mapping.

**Application Shells** carry the skip link, the single main landmark, the workspace switch, the command palette, and the theme toggle. Claimwick's shell holds its workspace switcher and its `Ctrl+K` palette outside the expense list.

**Page Layouts** carry one visible `h1` per state, the seven lifecycle states `loading`, `empty`, `signedOut`, `noBusiness`, `forbidden`, `error`, and `ready`, and at most four commands outside a hub screen. A library catalogue page shows its one `h1` in the ready state and in the empty state alike. Each screen type pattern is realised by one page template of the stack pack, and the Svelte pack names them on its [UI Package page](../packs/svelte/ui-package.md).

**Data Display** carries neutral right-aligned money with `tabular-nums`, row actions shown inline or as one menu decided per table, keyboard sort, selection, and paging, and a narrow-screen reflow that keeps row actions reachable. Claimwick's expense rows align amounts at the right edge and open one expense per row.

**Filters and Pagination** carry segmented count toggles, debounced search, a secondary filter disclosure, and active filter chips that name each applied filter. A library holds filter shows its ready count beside the search box and clears one chip at a time.

**Input Controls** carry accessible combobox, date, and range controls with explicit error states beside the field that failed. Claimwick's expense form names the receipt error on the receipt field, and a library hold form names an unavailable pickup date on the date field.

**Overlays and Commands** carry a focus trap, `Escape` dismissal, scroll unlock, focus restore to the opening control, and a confirmation step for an irreversible command, where a reversible removal offers undo instead. Claimwick's retention-hold dialog returns focus to its opening button when it closes.

**Workflow and Feedback** carry step progress, readiness checklists, action banners, and attention queues that lead to the screen that carries the work. Claimwick's home joins its spending summary with the approvals queue, and a library home joins its loans summary with ready holds.

**Headless Library** carries pure deterministic query, filter, sort, and paging helpers with no rendering of their own. A stack pack ships those helpers beside its registry items so every list in the product pages through the same tested logic.

The `svelte` pack maps these categories to the items in the [Svelte UI Registry](../packs/svelte/ui-package.md). A future `react` pack or an `android` pack maps the same eight categories to its own idiomatic items and keeps the same invariants. Adding a category to this page adds one mapping obligation to each pack, and removing one removes it from each pack.

### Multi-Option UX Decision Guides

Each multi-option pattern states one default and the conditions for each supported alternative. The seven plain tables below are the guides. A pack restates the default and alternatives beside its registry items, and a product that chooses another alternative states that choice in its records or its pack mapping.

**Create and Edit Surfaces**

| Choice | When to Pick It |
|:---|:---|
| Dialog (default) | 1 to 4 fields with no sub-rows |
| Drawer or Sheet | Quick edit or preview while the list stays in context |
| Full Page Form | Multi-line records, calculations, uploads, or 5 or more fields |

**Date Entry**

| Choice | When to Pick It |
|:---|:---|
| Typed Input with an Optional Calendar (`DateInput`) | Default for every date: the person types the date first, and the calendar trigger beside the field is on unless the field turns it off |
| Typed Input without a Calendar (`DateInput` with `showCalendarTrigger` off) | Known past dates, such as birth dates, where a calendar grid takes many clicks to reach the year |
| Range Picker (`DateRangePicker`) | Reporting or filtering date windows |

**Choice Controls**

| Choice | When to Pick It |
|:---|:---|
| Native or Stock Select (default) | 8 or fewer static options |
| Searchable Combobox | 9 or more options, accounts, customers, or async search |
| Multi-Select Combobox | Tags and multi-value filters |

**Destructive and Removal Commands**

| Choice | When to Pick It |
|:---|:---|
| Undo (default) | Reversible removal, archive, or void |
| Confirm Dialog | Irreversible command, such as a period close |
| Name-to-Confirm Dialog | Permanent deletion |

**Home and Dashboard Composition**

| Choice | When to Pick It |
|:---|:---|
| Attention-First Queue with KPI Cards (default) | Daily operational hubs, such as Claimwick approvals or library holds |
| Queue-First Inbox | High-volume triage desks |

**Table Presentation and Density**

| Choice | When to Pick It |
|:---|:---|
| Framed or Plain Table (default) | General lists |
| Ledger Surface with Compact Density | Financial registers, trial balances, and dense audit logs |

**Settings Navigation**

| Choice | When to Pick It |
|:---|:---|
| Vertical Section Rail from the `@2xl` container breakpoint, one horizontal row below it (default) | 4 or more settings facets |
| Single Page Sections | 1 to 3 settings facets |

### Stack UI Registries and Opt-Out Boundary

Layer 2, the stack UI Registry, sits between Layer 1 and Layer 4. Layer 1 holds the typed screen contracts and the generated navigation from `litespec sync`, as the [information architecture page](ui-ia.md) states. Layer 4 holds the runtime route-health sweep, the `axe-core` accessibility checks, and the journey runs, as the [verification page](ui-verification.md) states. A registry item renders inside a route; it holds no screen contract and it runs no verification tier.

A consumer that uses the stack UI Registry copies editable source into the product with `litespec ui registry add <name>` and keeps local edits in the copied source. The command copies the item's whole closure, every UI Registry item it depends on, in one pass. It writes nothing when a target file already holds local edits, and it lists the upstream primitives and npm packages the product still has to add. The Svelte pack page lists each item, the pattern category it maps to, and the checks that item ships with.

A consumer that uses another UI library or design system records a project waiver on the stack UI Registry provision for its stack. The waiver replaces Layer 2 only. Layer 1 screen contracts, navigation generation, and Layer 4 route-health, accessibility, and journey verification stay intact, so the same model checks and browser runs judge the product with either library.

## Standards

### Map Stack UI Registry Items to Core Patterns

**ID:** `litespec/core/ui-patterns#map-stack-ui-registry-items-to-core-patterns`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each stack UI Registry MUST map every registry item to one behavioral pattern category on this page and state the pattern the item implements for that stack.

**Rationale:** One mapping table per pack stops each stack from inventing its own pattern names for the same job. A reader who learns the eight categories on this page finds the same category names on every pack page, and a reviewer checks one mapping instead of re-deriving it per stack. Settled by [decision/0136-core-ui-patterns-and-stack-ui-registries](../intent/decisions/0136-core-ui-patterns-and-stack-ui-registries/0136-core-ui-patterns-and-stack-ui-registries.md).

**Example:** The Svelte UI Registry maps its page frame item to Page Layouts, its data table item to Data Display, and its shell items to Application Shells. Claimwick's expense list then reads the mapping on the pack page and finds the same category names on this page.

**Reviewed for:** Does each registry item in the stack pack page sit under one of the eight category names from this page? Check the pack catalog entries beside the category list in Concepts.

### Record the Pattern Source of Each UI Registry Item

**ID:** `litespec/core/ui-patterns#record-the-pattern-source-of-each-ui-registry-item`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each stack UI Registry MUST record, for every registry item, the pattern the item implements, one primary source with the date that source was read, and each departure the item makes from that source.

**Rationale:** A reviewer can judge a departure only against a named source, and a silent departure cannot be judged at all. The Svelte pack states where these fields sit in each item's registry metadata in `litespec/packs/svelte/ui-package#record-the-pattern-source-and-departures-of-each-ui-registry-item`.

**Example:** A Claimwick expense list's data table item records the pattern "ledger of rows with typed columns", one dated primary source, and its departure of exact decimal summary totals.

**Reviewed for:** Does each registry item's metadata hold a pattern, one source with its read date, and its departures? Check the registry entries beside the item source.

### Verify Every UI Registry Option

**ID:** `litespec/core/ui-patterns#verify-every-ui-registry-option`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each stack UI Registry MUST ship every consumer-adjustable prop, variant, slot, and edge state with preview demo coverage, unit tests for pure logic, responsive light and dark Playwright stress and axe-core checks, and visual verification.

**Rationale:** An adjustable option without a demo, a test, or a rendered check reaches products untested, and each consumer rediscovers the gap on a live route. Shipping the evidence with the item proves the option in the pack review, where a defect costs one fix instead of one fix per consumer. Removing an option removes its demo, test, and stress check in the same change, so no check exercises an option that no longer exists.

**Example:** Claimwick preview covers each `DateInput` state, the typed entry with its invalid message and the clear control, in light and dark modes at narrow and desktop widths before an expense form uses the input, and the pack unit tests cover its pure date logic.

**Reviewed for:** Does every adjustable prop, variant, slot, and edge state of each registry item have a showcase demo, unit tests for pure logic, and light and dark stress results? Check the demo loader registration and the stress suite beside the item source.

### Keep Contracts and Verification Independent of the UI Registry

**ID:** `litespec/core/ui-patterns#keep-contracts-and-verification-independent-of-the-ui-registry`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A consumer that waives a stack UI Registry for another UI library MUST keep Layer 1 screen contracts, navigation generation, and Layer 4 route-health, accessibility, and journey verification intact.

**Rationale:** Screen contracts and verification judge behavior that every UI library still provides: reachable screens, offered commands, accessible overlays, and working journeys. Tying them to one registry would force a product that chooses another library to surrender its contract and browser evidence with it, so the boundary waives the registry items alone.

**Example:** A library product that uses another component library keeps its catalogue screen contract and its route-health and journey runs, and records the waiver only against the stack registry provision.

**Reviewed for:** Does a consumer that waives the stack UI Registry still generate screen contracts and navigation and still run route-health, accessibility, and journey checks? Check the waiver record beside the generated contracts and the verification suite.

## Conventions

### Document Defaults and Alternatives for Multi-Option Patterns

**ID:** `litespec/core/ui-patterns#document-defaults-and-alternatives-for-multi-option-patterns`

**Strength:** default

**Applies to:** artifact: component

**Default:** Each stack UI Registry documents the default choice and the conditions for each supported alternative for every multi-option pattern it maps.

**Replacement:** A stack pack can replace this default with an explicit local convention that names its own default and alternative conditions in its pack page.

**Rationale:** A pack that lists alternatives without a default leaves each product to re-decide the same surface choice. The decision guides in Concepts settle the common defaults once, and a pack restates them beside its items so the reader meets the default where the item stands. The field counts and option counts in those guides are `default` thresholds that match no external source, so a pack may set its own threshold and state it.

**Example:** The Svelte UI Registry documents Dialog as the default create surface and Full Page Form for a Claimwick expense with receipt lines and 5 or more fields.

**Reviewed for:** Does each multi-option pattern in the stack pack name a default and the condition for each alternative beside its registry items? Check the pack page decision tables against the guides in Concepts.

### Confirm Only Irreversible Commands

**ID:** `litespec/core/ui-patterns#undo-reversible-removals-and-confirm-irreversible-commands`

**Strength:** default

**Applies to:** artifact: component

**Default:** A reversible removal, archive, or void takes effect at once with an undo action, a confirmation step guards only an irreversible command, and a permanent deletion also requires the reader to type the record's name.

**Replacement:** A stack pack can replace this default with an explicit local convention that names its own default in its pack page.

**Rationale:** A confirmation before every removal slows the reader and trains them to click through the question. Undo recovers from the same mistake without the question, and a confirmation keeps its force where no undo exists.

**Example:** Claimwick removes a receipt from a draft expense at once and offers Undo, and a library holds a permanent deletion of a branch behind a typed branch name.

**Reviewed for:** Does each reversible removal offer undo, and does each irreversible command carry a confirmation step? Check the destructive command sites in each stack pack's routes.

### Place Each Feedback Message Beside Its Cause

**ID:** `litespec/core/ui-patterns#place-each-feedback-message-beside-its-cause`

**Strength:** default

**Applies to:** artifact: component

**Default:** A message about one field sits inline beside that field, a message about the whole page is one banner per page placed before the page heading, a message that confirms a finished action is a toast, and a critical message never dismisses itself.

**Replacement:** A stack pack can replace this default with an explicit local convention that names its own feedback surfaces in its pack page.

**Rationale:** A message the reader cannot connect to its cause gets missed, and a toast that clears itself hides a failure that still needs a fix. One surface for each kind of message lets the reader learn where to look.

**Example:** A Claimwick receipt above the limit shows its message beside the receipt field, and a library hold that cannot be placed shows one banner before the page heading.

**Reviewed for:** Does each message sit beside its field, in the page's one banner, or in a toast, and does any critical message clear on its own? Check the feedback calls in each stack pack's routes.

### Decide Row Actions per Table

**ID:** `litespec/core/ui-patterns#decide-row-actions-per-table`

**Strength:** default

**Applies to:** artifact: component

**Default:** A table shows its row actions as inline icon buttons when it offers up to two distinct actions and as one menu per row from three, decided once from the union of its rows' actions so that the actions column keeps one shape.

**Replacement:** A stack pack can replace this default with an explicit local convention that names its own threshold in its pack page.

**Rationale:** Two icon buttons fit beside a row and stay visible, while a third crowds the row and hides its action behind a menu. A table that mixes both shapes changes its column width from row to row.

**Example:** A Claimwick expense table with Edit and Delete shows two inline icon buttons, and a library loans table with Renew, Return, Extend, and Report lost shows one menu per row.

**Reviewed for:** Does each table show inline icon buttons for up to two distinct row actions and one menu from three, with no mix within one table? Check the row action columns in the stack pack's routes and items.
