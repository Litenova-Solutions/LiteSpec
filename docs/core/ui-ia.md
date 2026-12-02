# User Interface Information Architecture

**Stack:** any

**Concern:** frontend-ui

People find work through pages, while modules bound writes. This page is for teams that build screens, on browser or device frontends. A page that mixes jobs sends each reader to the wrong place, so every route carries one job, one of the locked archetypes, and a reviewed place in navigation. The sitemap follows the person's work cadence, not the shape of the stored records. The [verification page](ui-verification.md) states how each route is approved and checked.

## Concepts

### One Job per Screen

Each screen serves one user job stated in one plain sentence in its `job` field. A screen that serves two jobs splits into two screens. The [Edges and Screens page](edges.md) states the screen record with its route or host, its offers, and the flow steps it serves; this page adds the structure that carries those fields.

A sitemap starts from user jobs and work cadences. A daily job, a periodic closing job, and a setup facet sit where the person looks for them, not where a backend module happens to own a write. An aggregate or module name is no reason for a route.

Claimwick's expense list serves "Find one expense among many and open it." Its expense form serves "Submit one expense with its receipt." The list leaves workspace settings alone, and the form leaves reports alone. A patron's borrow screen serves "Borrow one book with a hold," and the holds screen serves "Find a waiting hold and collect it."

On a phone the same discipline holds with tighter limits. Each Android screen serves one job with 2 to 3 actions. The desktop left sidebar becomes bottom navigation with 3 to 5 primary destinations, and a settings hub list opens one focused drill-down screen per configuration facet.

### The Sitemap and Jobs Table

The project records one sitemap and jobs table from its flows and use cases before frontend code is written or refactored. The owner approves the table, and every route review checks the route against its row. The rows come from jobs and work cadences; a backend module or aggregate list is not a second sitemap.

| Column | Meaning |
|:---|:---|
| `route` | The address the screen serves, such as `/expenses` or `/settings/policies`. |
| `navGroup` | The primary navigation group: daily work, periodic work, or settings. |
| `section` | The optional sub-nav parent for multi-facet areas, such as `settings`. |
| `archetype` | One of the locked archetypes below. |
| `job` | One plain sentence naming the single user job. |
| `commands` | The offered commands, 4 per screen at most. |

A browser entry point declares its `navigation`: named groups for daily work, periodic work, and settings, with `sections` for multi-facet areas such as settings with its ordered sub-nav items. The primary sidebar holds 3 groups and 10 items at the default level at most.

### Detail Levels

A browser entry point that serves everyday users and specialists declares ordered `detailLevels`, the first being the default level every audience sees. Each level carries an `id`, a `label`, and optional `audiences` listing the `actor/` identifiers it serves.

Navigation groups and items name the level that first shows them in `detailLevel`; a group or item without one shows at the default level. A higher level adds navigation and opens detail in place, and never hides default content. The entry point keeps the choice in `detailLevelStorage`: `person` follows the reader across devices, `browser` stays on one device.

Claimwick shows employees the everyday level and finance staff the finance level with its posting detail and ledger navigation. A library shows patrons the catalogue level and librarians the circulation level with its hold detail.

The schema allows 4 navigation groups in total: 3 groups at the default level and at most 1 group added by higher levels. A screen reached above the default level stays a full screen record with its own route and a direct deep link. Turning the higher level off hides the group from the sidebar and does not break a saved link.

### The Decomposition Table

Each job shape maps to exactly one page structure. The agent assigns use cases to screens by this table, and a route that uses another structure for the same shape carries an information architecture defect.

| User Job Shape | Structure | Example |
|:---|:---|:---|
| Independent setup facets that change on one cadence | `SettingsPage` with one bounded sub-navigation of 5 to 7 grouped facets, not a sub-route for every field | Claimwick groups `Organization`, `Policies`, `Integrations`, `Members`, and `Data and Export` in one settings area; approving an expense stays outside Settings |
| Workspace or business switching | Global app-shell switcher | One switcher in the sidebar or header; content pages carry no second switcher |
| Peer read and history views of one single record | `RecordPage` with URL-backed tabs | Expense detail (`/expenses/{id}`) with tabs: Overview, Payments and Reimbursements, History |
| One high-complexity decision with mutually exclusive branches | Focused `WorkPage` workbench with route-backed mode tabs or isolated mode components | Flagged-expense review keeps a compact pinned summary header plus isolated mode views (`Match`, `Split`, `Reject`), with each mode under 250 lines |
| Quick 1 to 3 field edit or irreversible confirmation on the current item | Modal dialog or right side sheet | Set or lift a retention hold, invite a member, confirm a destructive action |
| Complex creation or editing workflow with 4 or more inputs or multi-line items | Dedicated `FormPage` with capped form column width (`max-w-2xl` or `max-w-3xl`) | New expense report, mileage claim, reimbursement |

A `WorkPage` that resolves one high-complexity decision with mutually exclusive branches states each branch in `modes` with `name`, `label`, and `offers`. Each mode holds at most the `ui.limits.offers` commands, default 4, and renders in an isolated sub-component under 250 lines, so a cohesive workbench stays on one screen instead of splitting into artificial sub-routes. A `RecordPage` whose record offers different commands in different states names each state in `modes` the same way: the record stays one ordinary detail page, and the header shows only the commands its current state allows.

Operational work stays out of Settings. A settings area with facets that change on different cadences splits into bounded areas, not a growing flat list of 8 to 15 sub-routes.

A shape the table misses is a gap in this page, with no free choice behind it.

### The Six-Step Page Existence Gate

A job earns the smallest surface that can carry it. The team runs these six steps from smallest to largest and stops at the first match. A job that fits an earlier step never becomes a later surface.

1. Inline control or row action, or a `RulePopover` (`?`) beside the governed value. One governed figure, threshold, or derived total earns a `?` trigger that opens its rule text where the reader already stands. Claimwick shows the per-diem arithmetic beside the governed total.
2. Modal (`Dialog`). A command with 1 to 3 inputs, or an irreversible confirmation on the current item, earns a modal. Claimwick invites a member and confirms a destructive retention hold here.
3. Side sheet (`SideSheet`). A command with 4 to 8 contextual fields that needs the parent list visible earns a side sheet. Claimwick edits one policy facet here while the policy list stays on screen.
4. URL-backed tab. A peer view or filter of the same entity, on the same work cadence, earns a tab on the owning record page, synced to the breadcrumb. Claimwick shows Payments and Reimbursements beside Overview on the expense detail.
5. Wizard (`WizardPage`). A sequential high-stakes or irreversible multi-step workflow earns a wizard with a linear numbered stepper and a non-editable review summary. Claimwick files a mileage claim that needs per-leg entries before its review step.
6. Dedicated page. A job left over after the first five steps earns its own route: an independent recurring work cadence, a deep single-record inspection, or multi-line authoring. Claimwick submits a full expense report with receipt lines here.

### Behavior-to-UI Record Mapping

Each behavior record maps to exactly one surface from the gate above. The agent reads the record type first and assigns the surface from this table.

| Behavior Record | UI Surface | Example |
|:---|:---|:---|
| `flow` with sequential high-stakes steps | `WizardPage`, or an ordered route sequence when steps sit on different cadences | Claimwick files a mileage claim leg by leg, then shows its non-editable review summary |
| `use-case` list query | `ListPage` with one unified toolbar-plus-table card | Claimwick finds one expense among many at `/expenses` |
| `use-case` detail query | `RecordPage` with URL-backed tabs | Claimwick inspects one expense with Overview, Payments and Reimbursements, and History tabs |
| `use-case` command with 1 to 3 inputs | Modal `Dialog`, or an irreversible confirmation | Claimwick invites a member or confirms a destructive action |
| `use-case` command with 4 to 8 contextual fields | `SideSheet` with the parent list visible | Claimwick edits one policy facet beside the policy list |
| `use-case` command with multi-line authoring | `FormPage` on a dedicated route | Claimwick submits one expense report with receipt lines |
| `rule` | `RulePopover` (`?`) anchored beside the governed heading, field, or metric | Claimwick shows the per-diem arithmetic beside the governed total |
| `refusal` | Inline refusal notice on the originating surface, naming the violated rule | Claimwick refuses an over-limit expense where it was submitted, citing the policy rule |
| `setting` | One `SettingsPage` facet in the bounded sub-navigation | Claimwick edits notification preferences under settings |

### The Locked Archetypes

A route composes exactly one archetype and fills its declared slots. The product package owns the archetype components, and routes compose archetypes, layout primitives, and feature components.

Five standard page kinds are the default. Each answers one question, and a screen that answers one of these questions uses the matching kind with no decision. Peer sub-views of a list are tabs under the header, and each row opens that item's detail page. A form with repeated lines, such as an invoice with lines, is still a form. The header of a detail page holds the title, one state badge, and the commands the item's current state allows; cards hold facts and fields, never their own commands; facets of the item are tabs under the header.

| Archetype | Single Job | Max Content Width | Fixed Slots | Strict Guardrails |
|:---|:---|:---|:---|:---|
| `HomePage` | What needs my attention, and how are things going: guided first-run setup, or waiting work and a key period summary, one per entry point | `max-w-7xl` | `header`, `metricsRow`, `workList`, optional `summaryChart`, optional `overviewCards`; first-run onboarding shows a guided setup banner or checklist when the workspace holds no operational records | 5 flat top-level sections at most with 0 nested surfaces; no embedded settings or multi-field forms |
| `ListPage` | Which items are there, and which one do I open: search, filter, and open one item among many | `max-w-7xl` | `header` (1 primary CTA), optional `tabs` (URL-backed peer views), `filterBar`, one unified toolbar-plus-table card with a flush `DataTable` (or `emptyState`), `pagination` | One unified card; no secondary tables, charts, or rule boxes stacked below the table |
| `RecordPage` | What is this item, and what can I do with it now: one record summary, state, primary action, and peer views | `max-w-6xl` | `header` (title, state badge, 1 primary CTA, overflow menu), optional `tabs` (URL-backed), `main` (2 sections at most), optional `aside` (1 summary or history panel) | Peer facets move to `tabs` or sub-routes; no stacked drawers |
| `FormPage` | Create or change one item through one multi-field command, including forms with repeated lines | `max-w-3xl` (or `max-w-5xl` with context aside) | `header`, `sections` (`FormSection` groups of 6 fields at most on a 12-column `FieldGrid` of `FieldCell` spans), `footer` (`ActionBar` with primary plus cancel) | Typed value controls such as `MoneyField` with a visible currency prefix; form inputs stay clear of full desktop width; uniform 36px control height; submit buttons keep auto width on desktop and never stretch full-width |
| `SettingsPage` | How does this product or workspace behave: configure one domain or workspace area without vertical clutter | `max-w-5xl` | `sectionHeader`, `subNav` (sticky left nav on desktop, select or horizontal nav on mobile), `panel` (single focused `max-w-2xl` form or list plus optional preview `aside`) | One grouped facet per sub-route, typically 5 to 7 facets in one bounded area; consistent inline-save or single-list interaction across all siblings |

Every other archetype is an exception. A screen using one names at least one decision in `basedOn` stating why no standard kind fits, as `litespec/core/ui-ia#use-a-standard-page-kind-unless-a-decision-says-otherwise` states. Each exception serves one case:

| Archetype | Case It Serves |
|:---|:---|
| `WorkPage` | One high-complexity decision with mutually exclusive branches, such as a flagged-expense review with isolated mode views |
| `WizardPage` | One sequential high-stakes or irreversible multi-step workflow in linear order |
| `ReportPage` | Period summaries with tabular breakdowns, charts, and exports |
| `AuthPage` | Sign-in, carrying no other job |
| `OutcomePage` | A plain confirmation, carrying no other job |
| `LandingPage` | Orienting a new or anonymous reader and sending them to one next job |
| Custom `*Page` | A domain case registered under `ui.archetypes.custom` that no locked archetype covers |

`WorkPage` keeps its `header`, `contextPane` (document preview or compact summary), and `decisionPane` (focused mode tabs or single decision form, with optional `modes`), with a 2-column split on desktop, isolated per-mode sub-components under 250 lines, and 1 active form at most at a time. `WizardPage` keeps its `header`, numbered horizontal `stepper`, one-step-at-a-time `stepBody` with a non-editable review summary on the final step, and `footer` (`ActionBar`) on a centered `max-w-3xl` form surface, with linear steps and no skipped order.

`ReportPage` keeps its `header` (period selector and export action), optional `tabs`, optional `metricsRow`, and `reportBody` (grouped table and optional chart with table fallback), with 5 flat top-level sections at most, 0 nested surfaces, and read-only or export-only content. `LandingPage` keeps its `header`, `hero`, `entryPoints`, and `footer`, read-only with one primary call to action per entry and no tables or multi-field forms.

Layout primitives stay strictly typed: `FieldGrid` aligns rows in 12 columns, `ActionBar` orders primary, secondary, and danger actions with matching sizes, `PropertyList` aligns key-value columns with tabular numerals, and `MetricGrid` keeps symmetric desktop columns with no orphan trailing tile. Spacing follows a 4px and 8px scale, and text inputs, selects, date pickers, money inputs, and standard buttons keep a uniform 36px height, with 32px for compact table and inline actions.

Peer facets share one editing mechanism across siblings: inline section forms, dedicated sub-routes, modal dialogs, or drawers throughout. Screens hold 3 flat top-level sections at most with no nested surfaces, except `HomePage` and `ReportPage`, which hold 5 at most. Backend-mirrored folders hold API clients and data-fetching adapters alone.

### Consumer Configuration

A consumer registers extra domain archetypes under `ui.archetypes.custom` instead of bending a locked archetype. Each entry names `maxWidth`, `maxSections`, `slots`, and `allowNestedSurfaces`, and the model check reads the entry the same way it reads the locked table. A consumer registers a `CanvasPage` for canvas work, a `CatalogPage` for catalog browsing, a `CalendarPage` for calendar scheduling, or a `SplitIDEPage` for side-by-side editing; each entry states its own width, section cap, slots, and whether nested surfaces are allowed. Every custom archetype is an exception: a screen using one names a decision in `basedOn`.

Breadcrumbs stay configurable under `ui.breadcrumbs`. The `mode` takes `rooted-at-home`, `section-only`, `back-link`, or `off`, and `includeActiveTab` takes `true` or `false`. URL-backed tabs sync the active tab into the breadcrumb when `includeActiveTab` is `true`. Claimwick uses `rooted-at-home` with the active tab included, so the expense detail reads Home, Expenses, then the active tab.

### The Command Palette

An app shell can offer one global command palette opened with `Ctrl+K` or `Cmd+K`. It searches screens and records from one input and starts the primary actions the person already has permission to run. The palette keeps quick navigation and live record search off the top bar and out of the sidebar, and it adds no command to a screen's `offers`.

## Standards

### Declare Navigation on Each Browser Entry Point

**ID:** `litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** Each browser entry point MUST declare its `navigation` groups for daily work, periodic work, and settings, with `sections` for multi-facet areas carrying their ordered sub-nav items, at most 3 groups and 10 items shown at the default level, and at most 1 group added by higher levels. An entry point with more than one detail level MUST declare the levels in order in `detailLevels` with `detailLevelStorage` of `person` or `browser`.

**Rationale:** One reviewed list replaces one invented sidebar per route. Named groups keep daily and periodic work apart, and `sections` give multi-facet areas one ordered sub-nav. The schema allows 4 groups in total, so one specialist group sits beside the 3 default groups without pushing everyday work out of view. A screen reached above the default level stays a full screen record, and its route opens by direct link before the level is on.

**Example:** The Claimwick employee app declares daily work (`Home`, `Expenses`, `Approvals`), periodic work (`Reports`, `Close`), and settings (`Settings`, opening `/settings/organization` with its ordered sub-nav), and adds `Finance audit` at the finance level for the specialist who opens `/reports/audit` by link.

**Checked by:** `litespec model check` reports `record-invalid` for a browser entry point whose `navigation` holds more than 4 groups, more than 3 groups at the default level, more than 10 default items, or more than 1 group above the default level, and `detail-level-unknown` for a group, item or screen state naming a level the entry point does not declare.

### Derive Navigation from User Jobs Not Aggregates

**ID:** `litespec/core/ui-ia#derive-navigation-from-user-jobs-not-aggregates`

**Strength:** required

**Applies to:** artifact: record:entry-point, record:screen

**Statement:** Navigation groups, route paths, and screen titles MUST derive from user jobs and work cadences rather than mirroring backend modules or aggregates one to one.

**Rationale:** A person looks for the job they do, not the stored record a write touches. An employee opens `Expenses` and `Approvals`, not separate routes per backend aggregate such as `Receipts`, `PayoutBatches`, and `AuditLogs`; a patron opens `Borrow` and `Holds`, not `HoldRequests` and `LoanRecords`. The rule holds for a single-user app with no organization and for a client-only app with no hosted sign-in, where the same jobs still drive the routes. Settled by [decision/0129-job-first-ui-ia-disclosure-and-dashboards](../intent/decisions/0129-job-first-ui-ia-disclosure-and-dashboards/0129-job-first-ui-ia-disclosure-and-dashboards.md).

**Example:** Claimwick's expense list serves "Find one expense among many and open it," so its route is `/expenses`; its approval workbench serves "Clear one flagged expense," so its route is `/approvals/{id}` rather than `/receipts/{id}`.

**Reviewed for:** Does every navigation group, route, and screen title name a user job rather than an internal module or aggregate? Compare the entry-point navigation beside the module and aggregate list.

### Declare Each Screen Job and Archetype

**ID:** `litespec/core/ui-ia#declare-each-screen-job-and-archetype`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST declare `route`, its optional sub-nav parent in `section`, its `archetype` from the locked archetypes, its `job` as one plain sentence naming the single user job, its `offers`, its `primaryAction`, its `states`, and its `leadsTo`.

**Rationale:** A screen without a stated job and archetype is reviewed by feel. One sentence forces the one-job decision up front, and the archetype fixes which slots and guardrails the review checks. `primaryAction`, `states`, and `leadsTo` state what the person starts, what the page shows while busy or empty, and where each path continues. Organized jobs-first with locked archetypes and rendered-page proof by [decision/0124-jobs-first-ui-verification](../intent/decisions/0124-jobs-first-ui-verification/0124-jobs-first-ui-verification.md).

**Example:** Claimwick's expense list declares `route: /expenses`, `archetype: ListPage`, `job: "Find one expense among many and open it."`, `offers` with the list query and the new-expense command, `primaryAction: new-expense`, `states` for empty and loading, and `leadsTo` with the expense detail route.

**Checked by:** `litespec model check` reports `record-invalid` for a screen without `route`, `archetype`, `job`, `offers`, `primaryAction`, `states`, or `leadsTo`, and for an `archetype` outside the locked archetypes.

### Limit Each Non-Hub Screen to Four Offered Commands

**ID:** `litespec/core/ui-ia#cap-each-non-hub-screen-at-four-offered-commands`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A screen MUST offer at most 4 commands in `offers`, not counting read-only lookup queries explicitly typed as queries, and a `WorkPage` resolving one high-complexity decision with mutually exclusive branches, or a `RecordPage` whose record offers different commands in different states, MAY declare `modes` holding at most 4 commands per mode.

**Rationale:** Each offered command is a job the page claims. A fifth offer shares the page with a second job, and the decomposition table applies again. A mutually exclusive branch is not a second job: its commands count inside its own mode, against `ui.limits.offers` with default 4, and render in an isolated sub-component under 250 lines. Untyped reads count as offers until proven otherwise.

**Example:** Claimwick's flagged-expense review declares `modes` for `Match`, `Split`, and `Reject`, with 3 commands in each mode. Only the active mode renders, so the workbench stays one screen even though the branches together name more than 4 commands. Claimwick's expense record declares `modes` for `Draft` and `Submitted`: a draft offers submit and delete, a submitted expense offers withdraw, and the record stays one detail page.

**Checked by:** `litespec model check` reports `screen-command-limit` (level G) for a screen whose `offers` or one mode exceeds the limit after typed queries are excluded.

### Keep Route Files Small

**ID:** `litespec/core/ui-ia#keep-route-files-small`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route file MUST hold at most 350 lines with an explicit waiver decision covering any file above that limit.

**Rationale:** A route file of 500 to 1,500 lines holds several jobs, modes, or facets in one file. The count is the cheapest proxy for that defect, pushing modes into isolated parts and facets into sub-routes where the archetype guardrails check them. Teams treat 250 lines as the practical target, with the 350-line limit as the defect boundary.

**Example:** Claimwick's flagged-expense review keeps each mode view under 250 lines by isolating `Match`, `Split`, and `Reject` behind route-backed mode tabs.

**Checked by:** `litespec model check` reports `route-line-limit` (level S) for a route file over 350 lines.

### Compose Each Screen from Its Owners Queries

**ID:** `litespec/core/ui-ia#compose-each-screen-from-its-owners-queries`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A screen that shows data owned by several modules MUST join each owner's query, and a query that only shows another module's data belongs to that module.

**Rationale:** A screen that copies another module's data into its own query answers one question twice, and the copies drift apart. Joining each owner's query keeps one owner per fact.

**Example:** Claimwick's expense detail joins the spending query for the expense with the payouts query for its reimbursements.

**Reviewed for:** Does every screen join each owner's query, with no query that only shows another module's data? Check each screen beside the owning modules.

### Read Dashboard Summaries from Module-Owned Queries

**ID:** `litespec/core/ui-ia#read-dashboard-summaries-from-module-owned-queries`

**Strength:** required

**Applies to:** artifact: record:screen, route

**Statement:** An overview or dashboard screen MUST read bounded module-owned summary queries rather than paginating collection endpoints in a client loop to compute totals or charts.

**Rationale:** Joining each owning module's bounded summary query preserves single-module ownership without sending dozens of sequential paginated list requests from the browser. A client-side cursor loop also makes the visible total depend on when the loop stops, so two loads can disagree.

**Example:** Claimwick's HomePage joins spending's monthly-summary query with payouts' pending-count query in parallel, never paging through every historical expense list page in the browser.

**Reviewed for:** Does every HomePage and ReportPage read bounded summary queries from its owning modules, with zero client-side pagination loops computing metrics? Check overview screen data loaders beside the queries they call.

### Compose Each Route from One Locked Archetype

**ID:** `litespec/core/ui-ia#compose-each-route-from-one-locked-archetype`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST compose exactly one of the locked archetypes using only its declared slots.

**Rationale:** Open composition drifts: a list page grows a second form, a record page stacks drawers, a settings page buries a table. One archetype per route fixes the slots up front, and the declared slots keep each job in its approved shape.

**Example:** Claimwick's expense list composes `ListPage` and fills `header`, `filterBar`, `table`, and `pagination`.

**Reviewed for:** Does every route compose exactly one archetype and fill only its declared slots? Check each route against its archetype row.

### Use a Standard Page Kind Unless a Decision Says Otherwise

**ID:** `litespec/core/ui-ia#use-a-standard-page-kind-unless-a-decision-says-otherwise`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST use one of the five standard page kinds (`HomePage`, `ListPage`, `RecordPage`, `FormPage`, `SettingsPage`), unless its `basedOn` names at least one decision stating why no standard kind fits.

**Rationale:** Twelve archetypes offered as equal choices invite workbench pages for single records and queue navigation on detail pages. Five standard kinds cover the recurring jobs, and a decision keeps each remaining archetype tied to the case that needs it.

**Example:** Claimwick's expense decision keeps `WorkPage` with `basedOn` naming `decision/0006-focused-expense-decision`, which states that approval and refusal are mutually exclusive branches with their own commands; every other Claimwick screen uses a standard kind with no decision.

**Checked by:** `litespec model check` reports `screen-basis-missing` (level G) for a screen whose archetype is not a standard kind and whose `basedOn` names no existing decision, and `record-invalid` for a `basedOn` naming a record that is not a decision.

### Follow Overview Section List Detail Navigation

**ID:** `litespec/core/ui-ia#follow-overview-section-list-detail-navigation`

**Strength:** required

**Applies to:** artifact: record:entry-point, record:screen

**Statement:** Every entry point MUST follow overview, then section, then list, then detail, with each list row opening its detail page, each detail page carrying no previous, next, or queue navigation and no start-review flow and returning to the list it came from, and each faster flow added only after the standard pages exist as an exception page with its own decision.

**Rationale:** Queue navigation on a detail page turns one record into a work list and hides where the person stands. One address per record with a return to the list keeps the list as the queue and the record as the reading place.

**Example:** Claimwick's expense list at `/expenses` opens `/expenses/{id}` per row, the expense record carries no previous, next, or queue navigation, and leaving it returns to `/expenses`. The expense decision at `/expenses/{id}/decision` is the exception page with its own decision, added after the list and the record.

**Reviewed for:** Does every list row open its detail page, does every detail page return to its list with no queue navigation, and does every faster flow carry its own decision? Check each entry point beside its screens.

### Give Each Record Kind One Detail Page

**ID:** `litespec/core/ui-ia#give-each-record-kind-one-detail-page`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each record kind MUST have exactly one canonical detail page at its own address under its section, opened by every list row.

**Rationale:** Two detail pages for one record kind split the commands a state allows across two addresses, and the reader never learns which one to trust. One address per kind keeps the state, the commands, and the history in one place.

**Example:** Claimwick's expenses have one detail page at `/expenses/{id}`: the expense list opens it from every row, and approval, refusal, reimbursement, and erasure all start from what it shows.

**Reviewed for:** Does every record kind have exactly one detail address, and does every list row open it? Check each list beside its detail page.

### Show a Carried Document Beside Its Record

**ID:** `litespec/core/ui-ia#show-a-carried-document-beside-its-record`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A record that carries a document MUST render as a `RecordPage` showing the document in a column of equal width beside the facts, document first and sticky while the facts scroll, with facts editable until the record's state locks them and state changing the commands rather than the layout, and never as a narrow aside, a separate tab, or a different archetype.

**Rationale:** A receipt, a bill, a signed contract, or a scanned form is the proof the facts claim. A narrow aside shrinks the proof below reading size, a separate tab hides it at the moment of decision, and a different archetype rebuilds the record around one attachment. Equal columns keep the proof and the facts readable together.

**Example:** Claimwick's expense record shows the receipt in a column of equal width beside the expense facts, receipt first and sticky while the facts scroll; a draft expense edits its facts beside the receipt, and submission changes the commands, not the layout.

**Reviewed for:** Does every record carrying a document show it beside the facts in equal columns, document first and sticky, with the same layout in every state? Open each such record and check the columns.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-ia#declare-each-screen-job-and-archetype` and `litespec/core/ui-ia#compose-each-route-from-one-locked-archetype`.

Claimwick serves employees who submit expenses and managers who approve them. Its sitemap holds a `HomePage` at `/` showing the waiting approvals queue and one symmetric KPI strip, a `ListPage` at `/expenses` for finding one expense among many, a `RecordPage` at `/expenses/{id}` with URL-backed tabs for Overview, Payments and Reimbursements, and History, a `FormPage` at `/expenses/new` capped at `max-w-2xl` for submitting one expense with its receipt, a `ReportPage` at `/reports/spend` with a period selector and grouped table under its decision stating why a list does not fit, and a `SettingsPage` at `/settings/*` with one bounded sub-navigation across its grouped facets. Each route composes one archetype, offers 4 commands at most, and renders 5 flat sections at most on HomePage and ReportPage and 3 on every other route.
