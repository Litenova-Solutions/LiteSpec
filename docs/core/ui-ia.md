# User Interface Information Architecture

**Stack:** any

**Concern:** frontend-ui

People find work through pages, while modules bound writes.
This page is for teams that build screens, on browser or device frontends.
A page that mixes jobs sends each reader to the wrong place, so every route carries one job, one advisory screen archetype, and a reviewed place in navigation.
The [Screen Archetypes page](ui-page-types.md) states the intent taxonomy a screen record names.
The sitemap follows the person's work cadence, not the shape of the stored records.
The [verification page](ui-verification.md) states how each route is approved and checked.

## Concepts

### One Job per Screen

Each screen serves one user job stated in one plain sentence in its `job` field.
A screen that serves two jobs splits into two screens.
The [Edges and Screens page](edges.md) states the screen record with its route or host, its offers, and the flow steps it serves; this page adds the structure that carries those fields.

A sitemap starts from user jobs and work cadences.
A daily job, a periodic closing job, and a setup facet sit where the person looks for them, not where a backend module happens to own a write.
An aggregate or module name is no reason for a route.

Claimwick's expense list serves "Find one expense among many and open it." Its expense form serves "Submit one expense with its receipt." The list leaves workspace settings alone, and the form leaves reports alone. A patron's borrow screen serves "Borrow one book with a hold," and the holds screen serves "Find a waiting hold and collect it."

On a phone the same discipline holds, and each screen serves one job.
A settings list opens one focused drill-down screen per configuration facet.

### The Sitemap and Jobs Table

The project records one sitemap and jobs table from its flows and use cases before frontend code is written or refactored.
The owner approves the table, and every route review checks the route against its row.
The rows come from jobs and work cadences; a backend module or aggregate list is not a second sitemap.

| Column | Meaning |
|:---|:---|
| `route` | The address the screen serves, such as `/expenses` or `/settings/policies`. |
| `navGroup` | The primary navigation group: daily work, periodic work, or settings. |
| `section` | The optional sub-nav parent for multi-facet areas, such as `settings`. |
| `archetype` | The advisory screen archetype, from the [Screen Archetypes page](ui-page-types.md). |
| `job` | One plain sentence naming the single user job. |
| `commands` | The offered commands, 4 per screen at most. |

A browser entry point declares its `navigation`: named groups for daily work, periodic work, and settings, with `sections` for multi-facet areas such as settings with its ordered sub-nav items.
A navigation item may hold one level of child subpage links in `children` (with optional `defaultOpen: true`) when related jobs share a work area while each keeps its own focused route instead of sharing tabs on one overloaded screen.
The primary sidebar holds 3 groups and 10 top-level items at the default level at most.

### Home Overview and Queue

A `home` screen orients the reader with two parts: an overview of bounded summary figures, one from each owning module's summary query, and a queue of the work waiting for that reader.
Each queue item leads to the section, list, or detail page that carries the work; the home screen itself offers no second job beside orienting the reader.
Claimwick's home joins the period spending summary with the waiting approvals queue beside it, and a library home joins the loans summary with the ready holds queue.

### Detail Levels

One entry point serves everyday readers and specialists from one navigation with ordered `detailLevels`.
The first level is the default every audience sees.
Each level carries an `id`, a `label`, and optional `audiences` listing the `actor/` identifiers it serves.

Navigation groups and items name the level that first shows them in `detailLevel`.
A group or item without one shows at the default level, and shows from that level up.
A higher level adds navigation and opens detail in place, and never hides default content.
A screen reached above the default level stays a full screen record with its own route and a direct deep link.
Turning the higher level off hides the group from the sidebar and does not break a saved link.

The entry point keeps the choice in `detailLevelStorage`: `person` follows the reader across devices, `browser` stays on one device.
The stored choice changes what the reader sees, never what the product stores.

The model check reads the text the records state: screen titles, jobs, and the shown states at the default level.
Rendered component copy, tooltips, and dynamic strings sit outside the records, so a person judges them in review against the same plain-label rule.

Claimwick shows employees the everyday level and finance staff the finance level with its posting detail and ledger navigation.
A library shows patrons the catalogue level and librarians the circulation level with its hold detail.

The schema allows 4 navigation groups in total: 3 groups at the default level and at most 1 group added by higher levels.

### The Decomposition Table

Each job shape names an advisory `archetype` or a shared surface.
The agent assigns use cases to screens by this table; `archetype` states intent, and each stack pack maps it to its own default page template.
The advisory `archetype` values are `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, `landing`, and `custom`.
No `hub` archetype exists: a multi-part orienting surface that joins an overview with a queue names `home`, and a multi-part surface that resolves one decision across mutually exclusive branches names `workbench`.
A shape the table misses is a gap in this page, with no free choice behind it.

| User Job Shape | Structure | Example |
|:---|:---|:---|
| Independent setup facets that change on one cadence | `settings` archetype with one bounded sub-navigation, not a sub-route for every field | Claimwick groups `Organization`, `Policies`, `Integrations`, `Members`, and `Data and Export` in one settings area; approving an expense stays outside Settings |
| Workspace or business switching | Global app-shell switcher | One switcher in the sidebar or header; content pages carry no second switcher |
| Peer read and history views of one single record | `detail` archetype with URL-backed tabs | Expense detail (`/expenses/{id}`) with tabs: Overview, Payments and Reimbursements, History |
| One high-complexity decision with mutually exclusive branches | `workbench` archetype with route-backed mode tabs or isolated mode components | Flagged-expense review keeps a compact pinned summary header plus isolated mode views (`Match`, `Split`, `Reject`) |
| Quick contextual edit or irreversible confirmation on the current item | Modal dialog or right side sheet | Set or lift a retention hold, invite a member, confirm a destructive action |
| Complex creation or editing workflow with multiple inputs or multi-line items | `form` archetype on a dedicated route | New expense report, mileage claim, reimbursement |
| Sequential user input where each step depends on the answers to the previous steps | `wizard` archetype with a linear numbered stepper and a non-editable review summary | Claimwick collects mileage legs in order, then reviews them before submitting |
| Review of already computed values, ending in one lock or confirmation | Single-page `detail`, `report`, or `workbench` surface with a completeness checklist, the computed summary, and one lock confirmation, not a `wizard` | Claimwick reviews the computed period figures and locks the period from one page |

A `workbench` that resolves one high-complexity decision with mutually exclusive branches states each branch in `modes` with `name`, `label`, and `offers`.
Each mode holds at most the `ui.limits.offers` commands, default 4, and renders in an isolated mode component, so a cohesive workbench stays on one screen instead of splitting into artificial sub-routes.
A `detail` whose record offers different commands in different states names each state in `modes` the same way: the record stays one ordinary detail page, and the header shows only the commands its current state allows.

Operational work stays out of Settings.
A settings area with facets that change on different cadences splits into bounded areas, not a growing flat list.

### The Six-Step Page Existence Gate

A job earns the smallest surface that can carry it.
The team runs these six steps from smallest to largest and stops at the first match.
A job that fits an earlier step never becomes a later surface.

1. Inline control or row action, or a `Popover` (`?`) beside the governed value. One governed figure, threshold, or derived total earns a `?` trigger that opens its rule text where the reader already stands. Claimwick shows the per-diem arithmetic beside the governed total.
2. Modal (`Dialog`). A command with a few inputs, or an irreversible confirmation on the current item, earns a modal. Claimwick invites a member and confirms a destructive retention hold here.
3. Side sheet (`Sheet`). A command needing contextual fields that needs the parent list visible earns a side sheet. Claimwick edits one policy facet here while the policy list stays on screen.
4. URL-backed tab. A peer view or filter of the same entity, on the same work cadence, earns a tab on the owning record page, synced to the breadcrumb. Claimwick shows Payments and Reimbursements beside Overview on the expense detail.
5. Wizard (`wizard`). Sequential user input whose later steps depend on the answers to the earlier steps earns a wizard with a linear numbered stepper and a non-editable review summary, because the reader supplies the values step by step and cannot review the whole until the end. Claimwick files a mileage claim that needs per-leg entries before its review step. A review of values the product already computed, ending in a lock or a confirmation, earns no wizard: it stays on one page with its completeness checklist, its computed summary, and its lock confirmation together, so the reader checks every figure beside the confirmation that locks it. Claimwick reviews the computed period figures and locks the period from that single page.
6. Dedicated page. A job left over after the first five steps earns its own route: an independent recurring work cadence, a deep single-record inspection, or multi-line authoring. Claimwick submits a full expense report with receipt lines here.

### Behavior-to-UI Record Mapping

Each behavior record maps to exactly one surface from the gate above.
The agent reads the record type first and assigns the surface from this table.

| Behavior Record | UI Surface | Example |
|:---|:---|:---|
| `flow` with sequential user input | `wizard`, or an ordered route sequence when steps sit on different cadences | Claimwick files a mileage claim leg by leg, then shows its non-editable review summary |
| `flow` that reviews computed values and ends in a lock or confirmation | Single page with a completeness checklist, the computed summary, and one lock confirmation; no `wizard` | Claimwick reviews the computed period figures and locks the period from one page |
| `use-case` list query | `list` archetype for finding one record among many | Claimwick finds one expense among many at `/expenses` |
| `use-case` detail query | `detail` archetype with URL-backed tabs | Claimwick inspects one expense with Overview, Payments and Reimbursements, and History tabs |
| `use-case` command with a few inputs | Modal `Dialog`, or an irreversible confirmation | Claimwick invites a member or confirms a destructive action |
| `use-case` command needing contextual fields | `Sheet` with the parent list visible | Claimwick edits one policy facet beside the policy list |
| `use-case` command with multi-line authoring | `form` on a dedicated route | Claimwick submits one expense report with receipt lines |
| `rule` | `Popover` (`?`) anchored beside the governed heading, field, or metric | Claimwick shows the per-diem arithmetic beside the governed total |
| `refusal` | Inline refusal notice on the originating surface, naming the violated rule | Claimwick refuses an over-limit expense where it was submitted, citing the policy rule |
| `setting` | One `settings` facet in the bounded sub-navigation | Claimwick edits notification preferences under settings |

### Screen Archetypes

Each route fills the page template its stack pack maps its `archetype` to, and the record states no template, component, or layout.
The [Screen Archetypes page](ui-page-types.md) states the intent taxonomy.
Generated `screen-contracts.generated.ts` contracts bind screen identifiers, routes, archetypes, route-parameter href builders, offered use-case identifiers, required permissions, the display states each screen declares, and for a list screen its columns and list facts while routes render through the shared frame with one `h1` per state from upstream primitives, UI Registry items, and domain pieces.

### Breadcrumb Configuration

Breadcrumbs stay configurable under `ui.breadcrumbs`.
The `mode` takes `rooted-at-home`, `section-only`, `back-link`, or `off`, and `includeActiveTab` takes `true` or `false`.
URL-backed tabs sync the active tab into the breadcrumb when `includeActiveTab` is `true`.
Claimwick uses `rooted-at-home` with the active tab included, so the expense detail reads Home, Expenses, then the active tab.

### The Command Palette

An app shell can offer one global command palette opened with `Ctrl+K` or `Cmd+K`.
It searches screens and records from one input and starts the primary actions the person already has permission to run.
The palette keeps quick navigation and live record search off the top bar and out of the sidebar, and it adds no command to a screen's `offers`.

## Standards

### Declare Navigation on Each Browser Entry Point

**ID:** `litespec/core/ui-ia#declare-navigation-on-each-browser-entry-point`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** Each browser entry point MUST declare its `navigation` groups for daily work, periodic work, and settings, with `sections` for multi-facet areas carrying their ordered sub-nav items, at most 3 groups and 10 items shown at the default level, at most 1 group added by higher levels, and, when the entry point has more than one detail level, the levels in order in `detailLevels` with `detailLevelStorage` of `person` or `browser`.

**Rationale:** One reviewed list replaces one invented sidebar per route. Named groups keep daily and periodic work apart, and `sections` give multi-facet areas one ordered sub-nav. The schema allows 4 groups in total, so one specialist group sits beside the 3 default groups without pushing everyday work out of view. A screen reached above the default level stays a full screen record, and its route opens by direct link before the level is on.

**Example:** The Claimwick employee app declares daily work (`Home`, `Expenses`, `Approvals`), periodic work (`Reports`, `Close`), and settings (`Settings`, opening `/settings/organization` with its ordered sub-nav), and adds `Finance audit` at the finance level for the specialist who opens `/reports/audit` by link.

**Checked by:** `litespec model check` reports `record-invalid` for a browser entry point whose `navigation` holds more than 4 groups, more than 3 groups at the default level, more than 10 default items, or more than 1 group above the default level, and `detail-level-unknown` for a group, item or screen state naming a level the entry point does not declare.

### Derive Navigation from User Jobs Not Aggregates

**ID:** `litespec/core/ui-ia#derive-navigation-from-user-jobs-not-aggregates`

**Strength:** required

**Applies to:** artifact: record:entry-point, record:screen

**Statement:** Navigation groups, route paths, and screen titles MUST derive from user jobs and work cadences rather than mirroring backend modules or aggregates one to one.

**Rationale:** A person looks for the job they do, not the stored record a write touches. An employee opens `Expenses` and `Approvals`, not separate routes per backend aggregate such as `Receipts`, `PayoutBatches`, and `AuditLogs`; a patron opens `Borrow` and `Holds`, not `HoldRequests` and `LoanRecords`. The rule holds for a single-user app with no organization and for a client-only app with no hosted sign-in, where the same jobs still drive the routes.

**Example:** Claimwick's expense list serves "Find one expense among many and open it," so its route is `/expenses`; its approval workbench serves "Clear one flagged expense," so its route is `/approvals/{id}` rather than `/receipts/{id}`.

**Reviewed for:** Does every navigation group, route, and screen title name a user job rather than an internal module or aggregate? Compare the entry-point navigation beside the module and aggregate list.

### Keep Required Steps on the Default Level

**ID:** `litespec/core/ui-ia#keep-required-steps-on-the-default-level`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Every flow step MUST be served by a screen its actor reaches at the actor's default detail level: the first level whose `audiences` lists the actor, or the first level when none lists the actor.

**Rationale:** A step served only above its actor's default level hides everyday work behind specialist detail. Judging each step at its own actor's default level keeps everyday work on the everyday level: an administrator flow behind a higher level does not fail for the employee audience.

**Example:** Claimwick's employee watches each expense in the expense list at the everyday level, and the manager clears each flagged expense from the expense record the list leads to. A patron finds a held book from the catalogue at the patron default, while the librarian's circulation review stays at the librarian level.

**Checked by:** `litespec model check` reports `step-default-screen-missing` for a flow step whose actor cannot reach any serving screen at the actor's default detail level.

### Add Detail Without Removing Default Content

**ID:** `litespec/core/ui-ia#add-detail-without-removing-default-content`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** A higher detail level MUST only add navigation and open detail in place, leaving default-level content visible and stored data unchanged.

**Rationale:** Detail that removes everyday content punishes the reader for looking closer: the sidebar loses the list the reader came from. A higher level that only adds keeps the default level a safe subset for every audience. Read-only detail at every level keeps the stored record identical whatever the reader turns on.

**Example:** Claimwick's finance level adds the Finance audit group and opens posting detail beneath the expense figures; the everyday list, approvals, and stored expenses stay identical. The library's circulation level adds hold detail beneath the loan summary without moving the catalogue.

**Reviewed for:** Does every higher level only add: default groups and items still shown, stored values identical? Open each level beside the default and compare.

### Use Plain Labels on Default-Level Screens

**ID:** `litespec/core/ui-ia#use-plain-labels-on-default-level-screens`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** At the default level of a non-specialist audience, a glossary term declaring `plainLabels` MUST appear by its plain label, with codes, proper names, and opened disclosures exempt and a term without plain labels used there reported as a glossary gap.

**Rationale:** A specialist term on the default level stops a non-specialist reader at the first unknown word. The plain label keeps one concept with two wordings tied to one glossary term: records, types, and contracts keep the exact term while default screens show the readable one. A term with no plain label used at the default level names a wording nobody wrote, so the check reports the gap against the term instead of the screen.

**Example:** Claimwick shows `Travel claim` on the employee screen while the record keeps the canonical term; the finance audit screen above the default keeps the specialist wording. The library shows `Borrowed books` to patrons while its records keep the catalogue term.

**Checked by:** `litespec model check` reports `term-specialist-shown` for a default-level screen naming a glossary term by its specialist wording when the term declares `plainLabels`, and `term-plain-label-missing` for a glossary term without `plainLabels` used at the default level of a non-specialist audience.

### Declare Each Screen Job and Page Type

**ID:** `litespec/core/ui-ia#declare-each-screen-job-and-page-type`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST declare its `job` as one plain sentence naming the single user job, its `archetype` from the advisory archetypes, and its `states`; a screen reached by address also declares its `route`.

**Rationale:** A screen without a stated job and archetype is reviewed by feel. One sentence forces the one-job decision up front, `archetype` names the screen kind, and the stack pack maps each kind to one default page template that the route composes (`litespec/packs/svelte/ui-package#name-one-default-page-template-for-each-archetype`), `states` state what the page shows while busy or empty, `offers` name available commands, and `leadsTo` name where each path continues.

**Example:** Claimwick's expense list declares `route: /expenses`, `archetype: list`, a `job` naming the scan for one expense, `offers` with the list-expenses and submit-expense use cases, `leadsTo` with the expense record screen, and `states` for first-use, no-results, loading and error.

**Checked by:** `litespec model check` reports `record-invalid` for a screen without `job`, `archetype`, or `states`, and for an `archetype` outside the advisory archetypes.

### Name Each Display State with One of the Nine Tokens

**ID:** `litespec/core/ui-ia#name-each-display-state-with-one-of-the-nine-tokens`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each entry of a screen's `states` MUST name one of the nine lowercase tokens `loading`, `empty`, `first-use`, `no-results`, `not-found`, `forbidden`, `error`, `submitting`, or `refused`, where a list screen names `first-use` for a list with no data and adds `no-results` when its list query takes a filter input, and every other screen names `empty`.

**Rationale:** A closed vocabulary lets the screen contract type each state, lets every route mark the state it draws with the same token, and lets the state sweep reach each declared state by its name. `first-use` and `no-results` differ in what the page offers: a first-use list has no toolbar, while a no-results list keeps its filters so the person can change them. The ready state is not a declared state, so a screen that draws only its data declares an empty `states` list.

**Example:** Claimwick's expense list declares `first-use` for an employee with no expenses, `no-results` for a state filter that matches none, `loading` while rows load, and `error` when the list fails. Its filter input is the `state` choice of the list-expenses query.

**Checked by:** The record schema holds the nine tokens as an enum on each state name, so `litespec model check` reports `record-invalid` for any other name.

### Limit Each Screen to Four Offered Commands

**ID:** `litespec/core/ui-ia#limit-each-screen-to-four-offered-commands`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A screen MUST offer at most 4 commands in `offers`, not counting read-only lookup queries explicitly typed as queries, and a `workbench` resolving one high-complexity decision with mutually exclusive branches, or a `detail` whose record offers different commands in different states, MAY declare `modes` holding at most 4 commands per mode.

**Rationale:** Each offered command is a job the page claims. A fifth offer shares the page with a second job, and the decomposition table applies again. A mutually exclusive branch is not a second job: its commands count inside its own mode, against `ui.limits.offers` with default 4, and render in an isolated mode component. Untyped reads count as offers until proven otherwise.

**Example:** Claimwick's flagged-expense review declares `modes` for `Match`, `Split`, and `Reject`, with 3 commands in each mode. Only the active mode renders, so the workbench stays one screen even though the branches together name more than 4 commands. Claimwick's expense record declares `modes` for `Draft` and `Submitted`: a draft offers submit and delete, a submitted expense offers withdraw, and the record stays one detail page.

**Checked by:** `litespec model check` reports `screen-command-limit` (level G) for a screen whose `offers` or one mode exceeds the limit after typed queries are excluded.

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

**Example:** Claimwick's home joins spending's monthly-summary query with payouts' pending-count query in parallel, never paging through every historical expense list page in the browser.

**Reviewed for:** Does every home and report read bounded summary queries from its owning modules, with zero client-side pagination loops computing metrics? Check overview screen data loaders beside the queries they call.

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

**Statement:** A record that carries a document MUST render on a `detail` screen showing the document beside the facts in every state, with facts editable until the record's state locks them and state changing the commands rather than the layout, and never as a separate tab or a different archetype.

**Rationale:** A receipt, a bill, a signed contract, or a scanned form is the proof the facts claim. A separate tab hides it at the moment of decision, a different archetype rebuilds the record around one attachment, and stable document-and-facts layout keeps proof beside claims in every state.

**Example:** Claimwick's expense record shows the receipt beside the expense facts; a draft expense edits its facts beside the receipt, and submission changes the commands, not the layout.

**Reviewed for:** Does every record carrying a document show it beside the facts with the same document-and-facts layout in every state? Open each such record and check both content and layout.

### Give Every Page Its Screen Record

**ID:** `litespec/core/ui-ia#give-every-page-its-screen-record`

**Strength:** required

**Applies to:** artifact: route, record:screen; trace: yes

**Statement:** Every route a browser or device entry point serves MUST be the implementation of exactly one screen record.

**Rationale:** A page is where a person meets the product. An unrecorded page offers use cases nobody reviewed as a page: what it lets someone start, which flow step it carries, and which refusal it shows. One record per page, with one mark on the route, makes the page a reviewable promise, and lets every other link (calls, results, and flow coverage) follow from it.

**Example:** Claimwick's web route `/expenses` carries `implements: "screen/claimwick-app.expense-list"`, and the screen record at `behavior/entry-points/claimwick-app/screens/claimwick-app.expense-list/claimwick-app.expense-list.yaml` offers `use-case/spending.list-expenses`.

**Checked by:** `litespec model check` reports `screen-unimplemented` (level S) for a screen no route marks, and `behavior-unrecorded` (level S) for a route with no mark or a mark naming no screen.

### Give Every Screen a Route or a Host

**ID:** `litespec/core/ui-ia#give-every-screen-a-route-or-a-host`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST carry exactly one of `route` and `host`.

**Rationale:** A route screen without a route is unreachable, and an overlay with one is two pages fighting over a route. A route places a screen on its route, while a host places an overlay on the screen it opens on. Exactly one of the two places every page once.

**Example:** The Claimwick expense list carries the route `/expenses`, and its confirm overlay names the expense list in `host` instead.

**Checked by:** `litespec model check` reports `record-invalid` for a screen without exactly one of `route` and `host`.

### Match a Screen's Offers to Its Calls

**ID:** `litespec/core/ui-ia#match-a-screens-offers-to-its-calls`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A screen's `offers` MUST name every use case the route's own calls reach, by client call or by navigation to a marked endpoint route, and no use case that neither the route, its layouts, nor a screen the route links to reaches.

**Rationale:** `offers` is the recorded promise of what a person starts on the page, and the calls are what the page actually does. Where the two differ, the page gained a capability nobody recorded or the record promises one the page dropped, and comparing them on every run catches it without anyone re-reading the page. A layout call counts as reached for every screen under the layout, so the entry point use cases stay covered without repeating the frame read on each screen record. A link to another screen reaches the use cases that screen offers: a list offers the command its primary action opens on a form screen, and the form screen runs it.

**Example:** Claimwick's expense list offers `use-case/spending.list-expenses`, and its route calls `ListExpenses` through the generated client. Its primary action links to `/expenses/new`, whose screen offers `use-case/spending.submit-expense`, so the list offers that use case too. The expense erasure screen's back link calls `contract.leadsTo["screen/claimwick-app.expense-record"]?.({ expenseId })`, which names its target screen by id and links to the expense record screen as a path would, so what that screen offers counts as reached. The root layout's session read counts as reached for every screen under it, but no screen offers it.

**Checked by:** `litespec model check` reports `screen-offers-drift` (level S) for a screen whose `offers` miss a use case its route's own calls reach, or name a use case that neither its route, its layouts, nor a screen its route links to reaches, naming each use case on one side only.

### Limit Each Screen to Steps Its Use Cases Serve

**ID:** `litespec/core/ui-ia#limit-each-screen-to-steps-its-use-cases-serve`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A screen's `serves` MUST name only flow steps that a use case it offers serves through a browser or device entry point.

**Rationale:** A person achieves a flow step through use cases, and reaches those use cases on a screen. Naming the step on the screen lets the book say where each step happens. Checking it against the offered use cases catches a screen claiming a step its use cases carry poorly.

**Example:** Claimwick's expense form serves `step/submit-and-reimburse.submit-expense` because it offers `use-case/spending.submit-expense`, which serves that step.

**Checked by:** `litespec model check` reports `screen-serves-drift` (level G) for a served step no offered use case serves.

### Give Every Browser Step a Screen

**ID:** `litespec/core/ui-ia#give-every-browser-step-a-screen`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Every flow step a use case serves through a browser or device entry point MUST be served by at least one screen.

**Rationale:** A step a person achieves in a browser happens on some page. A step no screen serves is either carried by a page nobody recorded or not reachable at all, and then the book tells the reader nothing about where it happens. Two findings sit side by side: `step-use-case-missing` names a step no use case serves, and `step-screen-missing` names a step that a browser or device use case serves and no screen serves.

**Example:** Claimwick's `step/submit-and-reimburse.submit-expense` is served by the expense form.

**Checked by:** `litespec model check` reports `step-screen-missing` (level G) for a step a browser or device use case serves that no screen serves.

### Write the Sentence a Person Reads on Each Refusal

**ID:** `litespec/core/ui-ia#write-the-sentence-a-person-reads-on-each-refusal`

**Strength:** required

**Applies to:** artifact: record:screen, record:result

**Statement:** Every refusal result of a use case a screen offers MUST carry the sentence a person reads in `sentence`.

**Rationale:** A refusal a person triggers on a page is part of what the page says to them. Without a sentence, the person sees a code or a generic error. The sentence sits on the result in the product language, with one sentence per language beside it in `sentences`, the way glossary terms carry `labels`. That makes the wording a person reads record data the check reads beside the refusal. The sentence is needed only where a screen reaches the refusal, so refusals no person meets need none.

**Example:** Claimwick's expense form offers `use-case/spending.submit-expense`, whose `spending.receipt-missing` refusal result carries "Attach the receipt for this expense, then submit again." in `sentence`.

**Checked by:** `litespec model check` reports `refusal-sentence-missing` for a refusal result of a use case a screen offers that carries no `sentence`.

### Store the Detail Level with the Person

**ID:** `litespec/core/ui-ia#store-the-detail-level-with-the-person`

**Strength:** required

**Applies to:** artifact: record:entry-point

**Statement:** An entry point MUST store the detail-level choice with the person (`detailLevelStorage: person`), so the choice follows the reader to every device.

**Rationale:** A reader who turns on finance detail on a desktop and opens the phone expects the same sidebar. Person storage keeps one choice across devices; browser storage restarts the choice on each device, which suits a shared workstation better than a personal phone.

**Example:** Claimwick stores the finance choice with the person, so an auditor who turns on finance detail on a desktop keeps it on a phone.

**Reviewed for:** Does the entry point keep the choice where the audience works: with the person, or in the browser with the device boundary stated? Check the storage beside the audience's devices.

## Conventions

### Offer Detail in Place

**ID:** `litespec/core/ui-ia#offer-detail-in-place`

**Strength:** default

**Applies to:** artifact: record:screen, route

**Default:** Offer the reason behind a figure and the detail beneath it in place on the summary screen at every level, opening that detail by default at higher levels.

**Replacement:** A product that proves in-place detail confuses its readers links the detail to its own route and states the link in the screen's `leadsTo`.

**Rationale:** A figure without its reason sends the reader hunting across routes to trust one number. In-place detail keeps evidence beside the claim; opening it by default at higher levels spends the specialist's attention where it was asked for, while the default level stays calm.

**Example:** Claimwick's expense record carries the per-diem arithmetic beside the governed total at the everyday level, and opens the posting lines beneath it at the finance level. A patron's loan summary shows the due date with the reason beside it, and the librarian level opens the circulation notes beneath.

**Reviewed for:** Does each summary figure carry its reason and detail in place, opened by default above the default level? Open each summary at both levels and compare.

## Reference Example

This informative example demonstrates `litespec/core/ui-ia#declare-each-screen-job-and-page-type`, `litespec/core/ui-ia#follow-overview-section-list-detail-navigation`, `litespec/core/ui-ia#keep-required-steps-on-the-default-level`, `litespec/core/ui-ia#add-detail-without-removing-default-content`, and `litespec/core/ui-ia#use-plain-labels-on-default-level-screens`.

Claimwick serves employees who submit expenses and managers who approve them. Its sitemap holds a `home` screen at `/` joining the period spending summary with the waiting approvals queue, a `list` screen at `/expenses` for finding one expense among many, a `detail` screen at `/expenses/{id}` with URL-backed tabs for Overview, Payments and Reimbursements, and History, and a `settings` screen at `/settings/*` with one bounded sub-navigation across its grouped facets. Each list row opens its detail page with no previous, next, or queue navigation, and leaving the record returns to `/expenses`.

Claimwick declares the everyday level for employees and the finance level for finance staff, stored with the person. The expense list serves the employee's watch step at the everyday level and shows `Travel claim`; the finance level adds the Finance audit group and opens the posting lines beneath the expense figures without moving the everyday list. A patron finds a held book from the catalogue at the patron default with `Borrowed books`, while the librarian level opens circulation notes beneath the same summary.
