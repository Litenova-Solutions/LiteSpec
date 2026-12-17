# User Interface Screen Archetypes

**Stack:** any

**Concern:** frontend-ui

A screen's `archetype` is a stack-neutral intent value: it names the kind of behavior the screen serves, and it carries no component, layout, width or style. Each stack pack maps every archetype to its default page template, with `custom` composing the pack's shared frame and layout primitives, and `litespec sync` writes that template name into the screen contract. The [information architecture page](ui-ia.md) states navigation, screen jobs, flow links, detail levels, and reachability, while this page explains the screen archetypes.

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

`workbench` names a dense screen for one complex task, mutually exclusive branches, or repeated decision work. Claimwick's flagged-expense review separates match, split, and reject work; a library checkout desk combines ready holds, checkout, and returns for staff. Work that is not the facts of one record, such as a reconciliation matcher, is passed as the workspace: it replaces the record view in the content region, and the route marks its unsaved work so the unsaved-changes guard counts it.

### Wizard

`wizard` names a workflow in which the reader supplies values step by step and each step depends on the answers to the previous steps, ending in a review summary.
Claimwick's mileage claim collects legs before its review summary, and a library restricted-material request collects eligibility, approval, and pickup steps in order.
A review of values the product already computed, ending in one lock or confirmation, does not name `wizard`: it stays on one page under `detail`, `report`, or `workbench` with its completeness checklist and its lock confirmation together.
Claimwick reviews the computed period figures and locks the period from that single page.

### Report

`report` names period results with breakdowns, charts, summaries, exports, or drill-down screens. A Claimwick spend report groups expenses over a period; a library circulation report summarizes loans, returns, and holds over a period. A report with a period draws its two date parameters with the period picker. A report whose rows nest draws its results as a tree with exact subtotals, not as a table. A report prints from its own page: the shell navigation, the header commands, the parameters and the export buttons are left out of print, and table rows are not split across pages.

### Settings

`settings` names screens for changing product, workspace, account, or operational preferences. Claimwick organization settings adjust policy and members; library branch settings adjust hold periods and notifications.

### Auth

`auth` names identity, access, consent, recovery, or session screens. Claimwick sign-in starts a session; a library patron sign-in reaches patron holds and account history.

### Outcome

`outcome` names a plain confirmation of what happened and the next step. Claimwick confirms an expense was submitted; a library screen confirms a checkout or reservation.

### Landing

`landing` names an orienting screen for a new or anonymous reader that leads to one next job. Claimwick's anonymous landing explains expense submission and leads to sign-in; a library start page leads readers to catalogue search or patron sign-in.

### Custom

`custom` names a screen whose intent no other listed archetype describes. Each stack pack maps `custom` to its default page template, composed from the pack's shared frame and layout primitives; the Svelte pack maps `custom` to `PageFrame`, composed with layout primitives. A library reading-room booking screen can name `custom` when list and form do not match its intent; the record adds no layout, region, component, width, or styling data.

### Screen Contracts

`litespec sync` can emit typed screen-contract data and contract glue, including `screen-contracts.generated.ts`. A screen contract carries `id`, `route`, `archetype`, `template`, `shell` (`"ListScreenShell" | "DetailScreenShell" | "FormScreenShell" | "SettingsScreenShell" | null`), `transport` (`"api-client" | "server-session"`), `offlineCapable`, `searchParameters`, typed route-parameter href builders for `route` and `leadsTo`, offered use-case identifiers, permissions attached to the screen, and the `states` the screen declares, in record order, from the nine display state tokens of the [UI Information Architecture page](ui-ia.md).

A list screen also carries `columns`, one per field of its list query, with the table column kind its record type gives: `money`, `quantity`, `date`, `date-time`, `status`, `id` or `text`. Its `list` holds the `filters` (each caller choice input with its choices), the row `identity` (the id field the rows list as unique), `rowOpens` (the detail screen whose route takes that identity, or null) and the query's `defaultLimit`. The `defaultLimit` is the query's page size, or `null` when the query is not paged (paging mode `none`), so the list shows every row it returns.

A detail screen carries `detail`: its `read` query, the route parameter that names the record as `identity`, and its `facts`. The read query is the first offered query that is not paged and takes a caller identity, and the facts are its scalar output fields in record order, each with the kind the list columns use. A choice fact is a `status`. Object and list output fields are left out, so a nested approval record does not show as a fact. Claimwick's expense record reads `use-case/spending.read-expense` by `expenseId`, with the facts `expenseId`, `description` and `state`. The `detail` block is absent when the screen offers no such query.

A form screen carries `form`: the `command` it submits and its `fields`. The command is the one command the screen offers; when it offers several, the first in record order is taken, because the screen record does not say which one its form submits. Each field is a caller input of that command in record order. The input the command's `created` route names is left out, because the app mints that identity. Each field states its `kind` (the record type), `required`, and the `choices`, `identifies`, `contentTypes`, `maxSize` (in bytes), `fields` and `item` its record type carries, and `fromRoute` when the route supplies it. Claimwick's new expense form takes `amount`, `currency`, `description` and an optional `receipt`, and leaves out the minted `expenseId`.

An id field that identifies aggregate A is route-bound when the screen's route has a parameter named after A (its name in camelCase with `Id`, so `expenseId` for `aggregate/spending.expense`) and the command takes exactly one field that identifies A. The field then carries `fromRoute` with that parameter's name. A command with two fields that identify the same aggregate gets none, because the route cannot tell which one it names. The rule is computed from the route and the command's inputs, so the record does not change.

A route-bound field draws no control, takes no part in required validation, the error summary or the unsaved-changes comparison, and the route fills it from the address. Claimwick's erasure form takes its `expense` from `/expenses/{expenseId}/erasure` this way. The same rule holds for the decision fields of a workbench and the section fields of a settings screen.

A wizard screen carries `form` in the same way: the one command the wizard offers and its fields. A wizard has no step list in the record, so its steps are passed to the page as data.

A settings screen carries `settings`: its `sections`, one for each command the screen offers, in record order. Each section holds the command and its `fields`, derived as a form's fields are. A settings screen that offers no command carries an empty `sections` list. Claimwick's settings screen has a section for `use-case/spending.change-receipt-threshold`, with its `threshold` field, and one for `use-case/spending.change-reminder-preference`. A section with no `fields` draws only its route-owned body: the route draws a permission matrix or a rule builder in it through the page's section body, marks the section changed, and saves it through the section's own Save. Discard puts the section back to its saved state.

A report screen carries `report`: its `query`, its `parameters`, its `columns` and its `exports`. The query is the first offered query that is not a read of one record (an unpaged query that takes a caller identity, the rule the detail read uses) and that either pages its result or returns a list. The `parameters` are its caller inputs as form fields, the `columns` are its list output fields with the list column kinds, and the `exports` are the commands the screen offers, in record order. A report screen that offers no such query carries no `report` block.

Claimwick's reimbursement report reads `use-case/reporting.list-reimbursed-expenses`, with the columns `expenseId`, `employeeId`, `amount`, `currency` and `reimbursedAt`. Its export use case is a read-only query that writes a file, not a command, so its `exports` list is empty; see the open record gaps below.

A workbench screen carries `workbench`: the `read`, `identity` and `facts` of its record read, by the rules a detail screen uses, and its `decisions`, one for each command the screen offers, in record order, each with its `fields`. A workbench that offers no such read carries no `workbench` block. Claimwick's expense decision reads `use-case/spending.read-expense` by `expenseId`, and decides with `use-case/spending.approve-expense` and `use-case/spending.refuse-expense`.

The `template` line names the default page template of the archetype: the UI Registry item whose `defaultTemplateFor` names it, such as `ListPage` for `list`. That mapping is data in `registry/registry.json`. The contract is read by the route that binds it and by the page template for its archetype. `ListPage` draws the states, columns and filters from it, `DetailPage` draws the facts from `detail`, `FormPage` draws the controls from `form`, `WizardPage` draws the controls of its step from `form`, `SettingsPage` draws its sections from `settings.sections`, `ReportPage` draws its query, parameters, columns and exports from `report`, and `WorkbenchPage` draws the facts from `workbench` and the decisions from `workbench.decisions`. `PageFrame`, the default page template for `custom`, draws the shared frame only, and the route composes layout primitives inside it.

### Open Record Gaps

A money field draws two inputs, an amount and a currency code, because its record carries no fixed currency. The amount is kept as typed: a value with more decimals than its currency takes is refused, and never rounded.

A file field draws a file control when the route supplies an upload for it in `uploads`, checking the chosen file against its `contentTypes` and `maxSize` as the record states them. Without an upload the field draws a text input.

A list of objects draws a line editor when the route supplies its line configuration in `lineItems`. Each nested field becomes one column, and a failed cell is listed in the error summary. A money column named as the total column is summed into a total. Without that configuration the list draws a text input.

A date-time field draws a date, a time and a zone when the route supplies its configuration in `dateTimes`: the zones it lists, the zone it starts in, the hour cycle and the labels. Without that configuration it draws a text input for the local date and time. Its value is the instant with its UTC offset, such as `2026-12-14T09:30:00+01:00`, or `''` when empty.

A wall time that the clocks skip is not moved to a valid time: the field stays invalid and holds `null`, so the form refuses it. A wall time that happens twice is not picked for the user: the field offers both instants and binds the one chosen. Example: a Claimwick reminder at 02:30 on 2026-03-29 in Europe/Amsterdam is a skipped wall time, and the field asks for another time.

The record does not yet state the facts below. The contract covers each one with the rule shown, or leaves it out; none is extended in this release.

- A wizard has no step list, so the route passes its steps as data.
- A sign-in is no use case, so an `auth` screen offers no command and carries no `form` block.
- A form screen states no command, so the form takes the first command the screen offers in record order.
- A choice input says nothing about taking several values, so the contract never states a multiple-choice control.
- Fields have no display order, so they follow the command's record order.
- A money field has no currency in its record, so its control holds an amount and a currency code.
- An id reference has no server search, so its control is a plain choice of the referenced records.
- A text input has no long-text marker, so every text field is a single-line control.
- A date has no known-past-date marker, so a birth date takes the same control as any other date.
- A report's export is a command only when the record says so. A read-only query that writes a file is not an export, so `exports` is empty for it.
- A workbench that offers no read of one record carries no `workbench` block, so its decisions are not in the contract.

The contract names the page template and carries no layout maps, styles, or widths; frontend routes are written from the named template (or an opt-in CRUD shell when `shell: generated` is declared) and the record's behavior.

### Screen Sync Controls and Escape Hatches

A screen record can configure six optional fields for frontend code generation: `slices` (`generated` or `custom`), `forms` (`generated` or `custom`), `shell` (`generated` or `custom`, defaulting to `custom`), `transport` (`api-client` or `server-session`, defaulting to `api-client`), `offlineCapable` (`boolean`, defaulting to `false`), and `searchParameters` (`name`, `type: string | integer | boolean | choice`, `choices`, and `default`).

Setting `slices: custom` opts a screen out of generated data slices (`queries.generated.ts`, `commands.generated.ts`, `prefetch.generated.ts`, and `+page.ts`), and setting `forms: custom` opts it out of generated form controllers (`forms.generated.svelte.ts`). Setting `transport: server-session` (for BFF cookie-session routes) or `offlineCapable: true` (for hand-owned offline queues and IndexedDB loaders) skips generated command mutations, prefetches, route loaders, and form controllers while keeping typed route parameter helpers and screen permission tuples.

Setting `shell: generated` opts a page-placed CRUD screen (`list`, `detail`, `form`, or `settings`) with complete template facts into a slot-composed archetype shell (`ListScreenShell`, `DetailScreenShell`, `FormScreenShell`, or `SettingsScreenShell`). Non-CRUD screens (`workbench`, `report`, `wizard`, `home`, `outcome`, `auth`, `landing`, `custom`), multi-line editors, calendars, storefronts, offline scanners, and auth or onboarding flows stay `shell: custom`, and `litespec sync` records an error rather than falling back silently when `shell: generated` is placed on an ineligible screen.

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

**Example:** Claimwick's `list` expense screen states no component. The Svelte pack maps `list` to `ListPage`, while the record keeps the same `list` intent. The Svelte pack maps `custom` to `PageFrame` composed with layout primitives, while the record keeps the same `custom` intent.

**Reviewed for:** Inspect screen records, checking that no archetype value or field beside it states a component, region map, layout, width, style, token, or rendering contract, and that each stack pack maps every archetype to one default page template.

## Conventions

None.
