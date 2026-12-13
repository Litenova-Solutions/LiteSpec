# User Interface Screen Archetypes

**Stack:** any

**Concern:** frontend-ui

A screen's `archetype` records an advisory intent taxonomy value, not a rendering contract. It helps a team choose and review a screen by the kind of behavior it serves; it does not name a component, define a layout, set a width, prescribe rendering, or generate a route. The [information architecture page](ui-ia.md) states navigation, screen jobs, flow links, detail levels, and reachability, while this page explains the screen archetypes.

## Concepts

### Screen Archetypes

An `archetype` is one closed intent value on a screen record. The allowed values are `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, `landing`, and `custom`. A screen's `id`, `job`, `route`, `title`, `summary`, `offers`, `serves`, `fulfills`, `leadsTo`, `states`, `detailLevel`, and `terms` carry the behavioral facts that choose and review the screen; the archetype does not replace them.

### Home

`home` names an orienting screen with an overview and a queue: bounded summary figures from each owning module's summary query beside the work waiting for the reader, with each queue item leading to the section, list, or detail page that carries the work.
Claimwick's home joins the period spending summary with the waiting approvals queue, while a library home joins the loans summary with the ready holds queue and the due returns.

### List

`list` names a screen for finding one item among many and opening it. Claimwick's expense list at `/expenses` lists expenses and opens one record; a library catalogue lists books and opens one title.

### Detail

`detail` names a screen for inspecting one item, seeing its current state, and choosing available commands. A Claimwick expense record shows one expense with its receipt and permitted actions; a library record shows one book and its copy or hold options.

### Form

`form` names a screen for creating or changing one item. Claimwick's expense form submits one expense with its receipt; a library hold form requests one hold for one reader.

### Workbench

`workbench` names a dense screen for one complex task, mutually exclusive branches, or repeated decision work. Claimwick's flagged-expense review separates match, split, and reject work; a library checkout desk combines ready holds, checkout, and returns for staff.

### Wizard

`wizard` names a workflow in which the reader supplies values step by step and each step depends on the answers to the previous steps, ending in a review summary.
Claimwick's mileage claim collects legs before its review summary, and a library restricted-material request collects eligibility, approval, and pickup steps in order.
A review of values the product already computed, ending in one lock or confirmation, does not name `wizard`: it stays on one page under `detail`, `report`, or `workbench` with its completeness checklist and its lock confirmation together.
Claimwick reviews the computed period figures and locks the period from that single page.

### Report

`report` names period results with breakdowns, charts, summaries, exports, or drill-down screens. A Claimwick spend report groups expenses over a period; a library circulation report summarizes loans, returns, and holds over a period.

### Settings

`settings` names screens for changing product, workspace, account, or operational preferences. Claimwick organization settings adjust policy and members; library branch settings adjust hold periods and notifications.

### Auth

`auth` names identity, access, consent, recovery, or session screens. Claimwick sign-in starts a session; a library patron sign-in reaches patron holds and account history.

### Outcome

`outcome` names a plain confirmation of what happened and the next step. Claimwick confirms an expense was submitted; a library screen confirms a checkout or reservation.

### Landing

`landing` names an orienting screen for a new or anonymous reader that leads to one next job. Claimwick's anonymous landing explains expense submission and leads to sign-in; a library start page leads readers to catalogue search or patron sign-in.

### Custom

`custom` names a screen whose intent no other listed archetype describes. It adds no rendering definition. A library reading-room booking screen can name `custom` when list and form do not match its intent; it does not add layout, region, component, width, or styling data.

### Screen Contracts, Not Rendering

`litespec sync` can emit typed screen-contract data and contract glue, including `screen-contracts.generated.ts`. A screen contract carries `id`, `route`, `archetype`, `template`, typed route-parameter href builders for `route` and `leadsTo`, offered use-case identifiers, permissions attached to the screen, and the `states` the screen declares, in record order, from the nine display state tokens of the [UI Information Architecture page](ui-ia.md).

A list screen also carries `columns`, one per field of its list query, with the table column kind its record type gives: `money`, `quantity`, `date`, `date-time`, `status`, `id` or `text`. Its `list` holds the `filters` (each caller choice input with its choices), the row `identity` (the id field the rows list as unique), `rowOpens` (the detail screen whose route takes that identity, or null) and the query's `defaultLimit`. The `defaultLimit` is the query's page size, or `null` when the query is not paged (paging mode `none`), so the list shows every row it returns.

A detail screen carries `detail`: its `read` query, the route parameter that names the record as `identity`, and its `facts`. The read query is the first offered query that is not paged and takes a caller identity, and the facts are its scalar output fields in record order, each with the kind the list columns use. A choice fact is a `status`. Object and list output fields are left out, so a nested approval record does not show as a fact. Claimwick's expense record reads `use-case/spending.read-expense` by `expenseId`, with the facts `expenseId`, `description` and `state`. The `detail` block is absent when the screen offers no such query.

A form screen carries `form`: the `command` it submits and its `fields`. The command is the one command the screen offers; when it offers several, the first in record order is taken, because the screen record does not say which one its form submits. Each field is a caller input of that command in record order. The input the command's `created` route names is left out, because the app mints that identity. Each field states its `kind` (the record type), `required`, and the `choices`, `identifies`, `contentTypes`, `maxSize` (in bytes), `fields` and `item` its record type carries. Claimwick's new expense form takes `amount`, `currency`, `description` and an optional `receipt`, and leaves out the minted `expenseId`.

A wizard screen carries `form` in the same way: the one command the wizard offers and its fields. A wizard has no step list in the record, so its steps are passed to the page as data.

A settings screen carries `settings`: its `sections`, one for each command the screen offers, in record order. Each section holds the command and its `fields`, derived as a form's fields are. A settings screen that offers no command carries an empty `sections` list. Claimwick's settings screen has a section for `use-case/spending.change-receipt-threshold`, with its `threshold` field, and one for `use-case/spending.change-reminder-preference`.

A report screen carries `report`: its `query`, its `parameters`, its `columns` and its `exports`. The query is the first offered query that is not a read of one record (an unpaged query that takes a caller identity, the rule the detail read uses) and that either pages its result or returns a list. The `parameters` are its caller inputs as form fields, the `columns` are its list output fields with the list column kinds, and the `exports` are the commands the screen offers, in record order. A report screen that offers no such query carries no `report` block.

Claimwick's reimbursement report reads `use-case/reporting.list-reimbursed-expenses`, with the columns `expenseId`, `employeeId`, `amount`, `currency` and `reimbursedAt`. Its export use case is a read-only query that writes a file, not a command, so its `exports` list is empty; see the open record gaps below.

A workbench screen carries `workbench`: the `read`, `identity` and `facts` of its record read, by the rules a detail screen uses, and its `decisions`, one for each command the screen offers, in record order, each with its `fields`. A workbench that offers no such read carries no `workbench` block. Claimwick's expense decision reads `use-case/spending.read-expense` by `expenseId`, and decides with `use-case/spending.approve-expense` and `use-case/spending.refuse-expense`.

The `template` line names the default page template of the archetype: the UI Registry item whose `defaultTemplateFor` names it, such as `ListPage` for `list`. That mapping is data in `registry/registry.json`. The contract is read by the route that binds it and by the page template for its archetype. `ListPage` draws the states, columns and filters from it, `DetailPage` draws the facts from `detail`, `FormPage` draws the controls from `form`, `WizardPage` draws the controls of its step from `form`, `SettingsPage` draws its sections from `settings.sections`, `ReportPage` draws its query, parameters, columns and exports from `report`, and `WorkbenchPage` draws the facts from `workbench` and the decisions from `workbench.decisions`.

### Open Record Gaps

The record does not yet state the facts below. The contract covers each one with the rule shown, or leaves it out; none is extended in this release.

- A wizard has no step list, so the route passes its steps as data.
- A sign-in is no use case, so an `auth` screen offers no command and carries no `form` block.
- A form screen states no command, so the form takes the first command the screen offers in record order.
- A choice input says nothing about taking several values, so the contract never states a multiple-choice control.
- Fields have no display order, so they follow the command's record order.
- A money input is one value, with no currency and amount pair.
- An id reference has no server search, so its control is a plain choice of the referenced records.
- A text input has no long-text marker, so every text field is a single-line control.
- A date has no known-past-date marker, so a birth date takes the same control as any other date.
- A report's export is a command only when the record says so. A read-only query that writes a file is not an export, so `exports` is empty for it.
- A workbench that offers no read of one record carries no `workbench` block, so its decisions are not in the contract.

It does not emit generated page components, rendering templates, layout maps, styles, or widths; frontend routes are written by hand from actual screen behavior and idiomatic components.

## Standards

### Select One Screen Archetype

**ID:** `litespec/core/ui-page-types#select-one-screen-archetype`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST name one `archetype`, using `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, `landing`, or `custom`.

**Rationale:** One closed intent value lets agents, reviewers, and frontend implementers find comparable screens and check the record consistently without turning intent into a component contract. Settled by [decision/0133-page-types-and-screen-slots](../intent/decisions/0133-page-types-and-screen-slots/0133-page-types-and-screen-slots.md).

**Example:** The Claimwick expense list names `list`, the expense record names `detail`, the expense form names `form`, organization settings names `settings`, and a library catalogue names `list`.

**Reviewed for:** Read each screen record beside its `job`, `offers`, `states`, and `leadsTo`, checking that `archetype` holds one listed value and that no rendering field is added.

### Match Archetype to Behavioral Job

**ID:** `litespec/core/ui-page-types#match-archetype-to-behavioral-job`

**Strength:** advisory

**Applies to:** artifact: record:screen

**Statement:** A screen SHOULD choose the archetype whose behavioral shape best matches its `job`, naming `custom` when no other archetype fits.

**Deviation:** A screen names another listed archetype when its `job`, `offers`, `states`, or `leadsTo` show that another listed value fits better.

**Rationale:** A close match gives readers and agents a useful reference shape, while actual choices still come from the screen's offered use cases, states, navigation, job, and available screens.

**Example:** Claimwick flagged-expense review names `workbench`, Claimwick periodic spending names `report`, Claimwick expense submission names `form`, and a library reading-room booking screen can name `custom` when no listed archetype matches its intent.

**Reviewed for:** Compare `job`, `offers`, `states`, `leadsTo`, and `archetype`, checking that `custom` appears only when no listed archetype fits better.

### Keep Screen Archetype Stack-Neutral

**ID:** `litespec/core/ui-page-types#keep-screen-archetype-stack-neutral`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** The `archetype` field MUST NOT state a component, page region, layout, width, style, token, or rendering contract of any stack; each stack pack maps every archetype to its own default page template.

**Rationale:** A record that states no rendering keeps the same intent for a browser, a phone and a terminal. The mapping from archetype to template belongs to the stack, where it can change without touching a record.

**Example:** Claimwick's `list` expense screen states no component. The Svelte pack maps `list` to `ListPage` and an Android pack can map it to its own list screen, and the screen record is the same in both.

**Reviewed for:** Inspect screen records, checking that no archetype value or field beside it states a component, region map, layout, width, style, token, or rendering contract, and that each stack pack maps every archetype to one default page template.

## Conventions

None.
