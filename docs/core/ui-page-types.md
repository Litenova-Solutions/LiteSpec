# User Interface Page Types

**Stack:** any

**Concern:** frontend-ui

A page type is one named screen layout from the page type definitions, and each screen record names the page type it uses and fills that page type regions in `slots`.
This page is for anyone who defines a screen or reviews one, and it states the page types, the regions each page type fills, and the rules each screen follows.
One file, `schemas/page-types.yaml`, defines every page type, with its JSON Schema in `schemas/page-types.schema.yaml`.
The screen records, the model check, the generated routes, and the package components all read that file.
Read this page beside the [information architecture page](ui-ia.md), which states the sitemap, the job shapes, and the guardrails each page type keeps.

## Concepts

### The Page Type Definitions

One file, `schemas/page-types.yaml`, defines every LiteSpec page type, with its JSON Schema in `schemas/page-types.schema.yaml`.
Each entry states `standard`, `generated`, `width`, `maxSections`, `regions`, and `job`.

- `standard`: `true` for the five standard page types, `false` for the special page types.
- `generated`: `true` when `litespec sync` writes the route, `false` when the route is written by hand from the package components.
- `width`: one of `form`, `narrow`, `medium`, or `wide`.
- `maxSections`: the most flat top-level sections the page holds.
- `job`: the one question the page type answers.
- `regions`: the ordered map of region name to its definition.

A width is one of `form`, `narrow`, `medium`, or `wide`, and the package maps them to `max-w-3xl`, `max-w-5xl`, `max-w-6xl`, and `max-w-7xl`.
`maxSections` caps the flat top-level sections the page holds, and `job` states the one question the page type answers.
`regions` is the ordered map of region name to its definition, with `holds` naming what the screen writes in that slot, `required` marking slots every screen fills, `min` and `max` bounding list regions, `maxFields` bounding one field group, `of` naming the region whose use case the fields belong to, `pageType` naming the page type a named screen uses, and `excludes` naming regions the slot never appears with.

| Page Type | Standard | Generated | Width | Max Sections | Job |
|:---|:---|:---|:---|:---|:---|
| `HomePage` | `true` | `true` | `wide` | 5 | What needs my attention, and how are things going? |
| `ListPage` | `true` | `true` | `wide` | 3 | Which items are there, and which one do I open? |
| `RecordPage` | `true` | `true` | `medium` | 3 | What is this item, and what can I do with it now? |
| `FormPage` | `true` | `true` | `form` | 6 | How do I create or change this one item? |
| `SettingsPage` | `true` | `true` | `narrow` | 4 | How does this area of the product or workspace behave? |
| `WorkPage` | `false` | `false` | `wide` | 2 | Which branch do I decide for this one item? |
| `WizardPage` | `false` | `false` | `form` | 1 | How do I finish this ordered, high-stakes task one step at a time? |
| `ReportPage` | `false` | `false` | `wide` | 5 | What happened over this period? |
| `AuthPage` | `false` | `false` | `form` | 1 | Who are you, and what do you allow? |
| `OutcomePage` | `false` | `false` | `form` | 1 | What just happened, and what do I do next? |
| `LandingPage` | `false` | `false` | `wide` | 3 | Where do I start? |

### Standard and Special Page Types

Five standard page types cover the recurring jobs, and a screen that answers one of these questions uses the matching type with no extra reason.
Six special page types serve one case each, and a custom `*Page` covers a domain case no locked page type covers.

- `WorkPage`: one high-complexity decision with mutually exclusive branches.
- `WizardPage`: one sequential high-stakes or irreversible multi-step workflow in linear order.
- `ReportPage`: period summaries with tabular breakdowns, charts, and exports.
- `AuthPage`: sign-in, carrying no other job.
- `OutcomePage`: one plain confirmation, carrying no other job.
- `LandingPage`: orienting a new or anonymous reader and sending them to one next job.
- Custom `*Page`: a domain case registered under `ui.pageTypes.custom` that no locked page type covers.

### What Each Region Holds

Each region definition names what the screen record writes in that slot in `holds`, and the slot value resolves against the named source.

| Holds | The Slot Value | Resolved Against |
|:---|:---|:---|
| `listQuery` | A use case id | An offered query use case returning a collection |
| `detailQuery` | A use case id | An offered query use case returning one record |
| `query` | A use case id | An offered query use case of either shape |
| `command` | A use case id | An offered command use case |
| `commands` | A list of use case ids | Offered command use cases |
| `export` | A use case id | An offered query whose result the reader saves, or an offered command that produces and records the export |
| `exports` | A list of use case ids | Offered queries that each return one file of the record |
| `field` | One output field name | A field of the region query output |
| `inputField` | One input field name | An input field of the region query or command |
| `outputFields` | A list of output fields | Fields of the region query output |
| `inputFields` | A list of input field names | Input fields of the region query or command |
| `fieldGroups` | A list of titled field groups | Fields of the region command or query |
| `lines` | One collection field with its columns | A list output or input of the region query or command |
| `screen` | A screen id | An existing screen, optionally of a named page type |
| `screens` | A list of screen ids | Existing screens |
| `entryPoints` | A list of entry point ids | Entry points that open a start screen |
| `sentence` | One sentence | None, and `litespec model review` judges it |
| `modes` | A list of named modes with offers, each naming its states in `when` | States of the record with offered commands |
| `tabs` | A list of named tabs with sections | Sections shaped as field groups |
| `steps` | A list of titled steps with fields | Input fields of the type command |
| `views` | A list of named filter presets | Saved views of the list query |
| `facet` | The entry point section item | The section item this screen is |
| `context` | A document field or field groups | The region query |
| `drawing` | A component name | A `*.visual.svelte` file in the product |
| `metrics` | A list of queried figures | Bounded module-owned summary queries |
| `workLists` | A list of work lists | Offered queries with columns and a row target |
| `variants` | A list of command variants | Commands with sections of that command |
| `settingGroups` | A list of setting groups | Queries or commands of the settings area |
| `chart` | A chart description | A bounded summary query with its series |
| `onboarding` | A first-run description | A sentence with steps, shown with no operational records |

An output field shows with `as` as `text`, `money`, `date`, `stateBadge`, `link`, or `cell:<Name>`, where `text` is the default and `cell:<Name>` names a product cell component. In a table whose rows open a screen (`rowOpens`), the `link` column carries each row's link, and the first column carries it when no column is a `link`, so every row the reader can open shows a link.

Several regions share entry shapes: `inputFields` entries are field names or `{from, to}` date ranges counting as one filter each, and `fieldGroups` entries carry `{title, fields}` where each field is `{field, span?, as?, options?, suggestedBy?}` with `span` of 3, 4, 6, 8, or 12 and `as` naming how the page renders the field.
On a form, `options` carries `{query, list?, value, label, inputs?}` and offers the rows of an offered query as the field's choices, and `suggestedBy` carries `{query, field, inputs?}` and fills the field with an offered query's proposal until the reader changes it. The Claimwick expense form offers the categories of the company as choices for an expense's category, and proposes a category from the merchant the reader typed.

The list regions take entries of these shapes.

| Entries | Shape | Notes |
|:---|:---|:---|
| `workLists` | `{title, query, columns, rowOpens}` | - |
| `variants` | `{label, command, sections}` | - |
| `groups` | `{title, query, command, fields}` or `{title, query, list?, columns, rowOpens}` | Never both `fields` and `columns`; `list` names the list output the columns read when the query outputs more than one list |
| `lines` | `{field, columns, rowOpens?, rowInputs?}` | A form line column is a field name or `{field, options}`; a record line's `rowOpens` names the screen an item opens, and `rowInputs` maps an address input of that screen to the item field that fills it when the names differ |
| `metrics` | `{query, field, label, inputs?}` | - |
| `chart` | `{query, series}` | - |
| `onboarding` | `{sentence, steps}` | - |
| `context` | `{query, fields}` | - |

### Queries Beside the Region Source

A record `metrics` entry, an `options` entry and a `suggestedBy` entry each name a query beside the region source, and the page fills each of its inputs by name from the page address, then the loaded record, then the form values. An input that identifies a record named in the entry point's `session.holds` comes from the session through the module helper, as a command input does, unless the entry maps it to a field.

When a query input and the field that fills it have different names, the entry maps them in `inputs`, written as `{<input>: <field>}`, and every other input still fills by its own name. An input that none of them fills leaves the query unanswerable, so the check reports it as unresolved. The Claimwick expense record shows the number of the employee's expenses still waiting for a receipt, and the query takes the employee from the loaded expense.

A `metrics` entry whose `field` names a list output shows the number of items in the list, as a Claimwick manager's record of a team shows how many expenses still wait for a decision from the team's waiting list.
These queries change nothing, so they never count toward the four commands a screen offers.

### Commands That Run in Place

A command in `primary` or `commands` runs in place when the page fills every input it needs from the page address, the loaded record, a minted key, or the files the reader picks, and the server fills each input whose `origin` is `verified-claim` or `derived`. The files are one input of type `file`, or one `list` input whose items are of type `file`. A command that needs any other input opens the screen in `leadsTo` that offers it.
The Claimwick receipt inbox runs its upload command in place from the list: the reader picks one or more scanned receipts, and the page mints the receipt keys and refreshes the list.

### The Page Type Regions

The tables below repeat `schemas/page-types.yaml` for the reader, and the file stays the authority where they differ.

### HomePage Regions

A `HomePage` answers what needs attention and how things are going, as the Claimwick home does with its waiting approvals queue and one key period summary.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `metrics` | `metrics` | - | max 4 | - | - |
| `workLists` | `workLists` | `true` | max 4 | - | - |
| `summaryChart` | `chart` | - | - | - | - |
| `onboarding` | `onboarding` | - | - | - | - |

### ListPage Regions

A `ListPage` answers which items exist and which one to open, as the Claimwick expense list does at `/expenses`.
A list that offers one export names it in `export`: a query when the reader only saves what it reads, as the Claimwick export of approved expenses for a payout batch is, or a command when producing the export records something, as the library loan list does when it marks the loans of a period reported.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `query` | `listQuery` | `true` | - | - | - |
| `primary` | `command` | - | max 1 | - | - |
| `export` | `export` | - | - | - | - |
| `views` | `views` | - | max 5 | - | - |
| `filters` | `inputFields` | - | max 4 | `query` | - |
| `moreFilters` | `inputFields` | - | max 8 | `query` | - |
| `columns` | `outputFields` | `true` | max 8 | `query` | - |
| `rowOpens` | `screen` | - | - | - | `pageType: RecordPage` |
| `empty` | `sentence` | `true` | - | - | - |

### RecordPage Regions

A `RecordPage` answers what one item is and what to do with it now, as the Claimwick expense record does with the receipt beside the facts.
A record names in `exports` the queries that each return one file of it, as the Claimwick expense record offers the original receipt, and its line items open their own screen through `rowOpens`, as a library loan record opens each borrowed copy.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `query` | `detailQuery` | `true` | - | - | - |
| `title` | `field` | `true` | - | `query` | - |
| `state` | `field` | - | - | `query` | - |
| `metrics` | `metrics` | - | max 4 | - | - |
| `commands` | `commands` | - | max 4 | - | - |
| `exports` | `exports` | - | max 3 | - | - |
| `modes` | `modes` | - | - | - | - |
| `document` | `field` | - | - | `query` | - |
| `tabs` | `tabs` | - | - | `query` | excludes `sections` |
| `sections` | `fieldGroups` | - | max 2 | `query` | excludes `tabs` |
| `lines` | `lines` | - | max 2 | `query` | - |
| `aside` | `fieldGroups` | - | max 1 | `query` | - |

### FormPage Regions

A `FormPage` answers how to create or change one item, as the Claimwick expense form does for submitting one expense with its receipt.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `command` | `command` | `true` | - | - | - |
| `load` | `detailQuery` | - | - | - | - |
| `sections` | `fieldGroups` | `true` | max 6 per group | `command` | - |
| `lines` | `lines` | - | - | `command` | - |
| `variants` | `variants` | - | max 3 | - | - |
| `cancelTo` | `screen` | `true` | - | - | - |

### SettingsPage Regions

A `SettingsPage` answers how one area of the product or workspace behaves, as the Claimwick organization settings do.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `facet` | `facet` | `true` | - | - | - |
| `groups` | `settingGroups` | `true` | max 4 | - | - |

### WorkPage Regions

A `WorkPage` answers which branch to decide for one item, as the Claimwick flagged-expense review does with its isolated mode views.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `query` | `detailQuery` | `true` | - | - | - |
| `context` | `context` | - | - | `query` | - |
| `decision` | `modes` | `true` | - | - | - |

### WizardPage Regions

A `WizardPage` answers how to finish one ordered high-stakes task step by step, as the Claimwick mileage claim filing does with its linear stepper and review summary.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `command` | `command` | `true` | - | - | - |
| `steps` | `steps` | `true` | min 2 | `command` | - |
| `review` | `sentence` | `true` | - | - | - |

### ReportPage Regions

A `ReportPage` answers what happened over one period, as the Claimwick spend report does with its period selector and grouped table.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `query` | `query` | `true` | - | - | - |
| `period` | `inputFields` | - | max 2 | `query` | - |
| `metrics` | `metrics` | - | max 4 | - | - |
| `body` | `outputFields` | `true` | - | `query` | - |
| `chart` | `chart` | - | - | - | - |
| `drill` | `screen` | - | - | - | - |
| `export` | `export` | - | - | - | - |

### AuthPage Regions

An `AuthPage` answers who the reader is and what they allow, as the Claimwick sign-in does with no other job.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `query` | `query` | - | - | - | - |
| `details` | `outputFields` | - | max 6 | `query` | - |
| `commands` | `commands` | - | max 2 | - | - |

### OutcomePage Regions

An `OutcomePage` answers what just happened and what to do next, as the Claimwick submission confirmation does.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `sentence` | `sentence` | `true` | - | - | - |
| `next` | `screen` | - | - | - | - |

### LandingPage Regions

A `LandingPage` answers where to start, as the library catalogue start page does with its entry points.

| Region | Holds | Required | Limit | Source | Also |
|:---|:---|:---|:---|:---|:---|
| `entryPoints` | `entryPoints` | `true` | - | - | - |

### Screen Slots and Reasons

`pageType` names the page type the screen uses.
`slots` holds the regions of the page type, with further keys only for the regions of a custom page type, and the check reports a key the page type does not define, so a screen fills only the regions its page type defines.
`why` holds one or two sentences stating why the screen does not use a standard page type, and it stays on non-standard screens only.

`custom` holds `width` and `regions` when `pageType` is `custom`, using the same region format as the definitions file.
On a screen, `basedOn` carries no page type reason, the `primary` and `commands` regions hold the offered commands, the `export` region holds an offered query or command, and each slot names its fields from the region query or command, with a custom region naming its source in `from`.
`offers` stays the authored list of use cases the screen offers, and every use case a slot names also appears in `offers`.

The model check reports an unknown slot key, a missing required region, an unresolvable reference or a use case missing from `offers`, a region over its limit, a missing or unexpected `why`, an invalid custom layout, and a route composing another page type than its screen names, while the command limit, reachability, and dead-end checks read the same `slots` for the commands and fields they govern.

### Custom Page Types

A screen with `pageType: custom` defines its layout on the record when no other screen shares it, and a custom layout several screens share is declared once in the project file under `ui.pageTypes.custom`.
Each shared entry names `name` ending in `Page`, `why` stating why no LiteSpec page type fits, `width` with one of the four widths, and `regions` in the same format as the definitions file.

Each screen names the shared layout in `pageType`, and custom page routes are written by hand.
A custom page type that two unlike products declare with the same regions is evidence for a new LiteSpec page type, and it enters the definitions file with its package component, its gallery page, its Claimwick or library instance, and its docs row in one change, as `litespec/core/maintaining#propose-a-repeated-custom-layout-for-promotion` states. The rules for the definitions file itself live on the [design rules page](designing.md).

## Standards

### Fill Only Regions the Page Type Defines

**ID:** `litespec/core/ui-page-types#fill-only-regions-the-page-type-defines`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST fill only the regions its page type defines in `slots`.

**Rationale:** A closed key set keeps each page type in its approved shape. An extra key rebuilds the layout outside the guardrails, and the review loses the fixed slots it checks.

**Example:** The Claimwick expense list fills `query`, `primary`, `filters`, `columns`, `rowOpens`, and `empty`, and a `tabs` key on that screen fails the check.

**Checked by:** `litespec model check` reports `screen-slot-unknown` (level S) for a slot key the page type does not define.

### Fill Every Required Region

**ID:** `litespec/core/ui-page-types#fill-every-required-region`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen MUST fill every region its page type marks required.

**Rationale:** A required region carries the job the page type answers. A list with no columns, a form with no sections, or a booking page with no entry points leaves the reader with chrome and no content.

**Example:** A `ListPage` with no `columns` fails the check, as does a `FormPage` with no `sections` and a `LandingPage` with no `entryPoints`.

**Checked by:** `litespec model check` reports `screen-slot-missing` (level S) for a required region with no value.

### Resolve Every Slot Reference Against Its Source

**ID:** `litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Every use case, field, and screen a slot names MUST resolve to an offered use case, a field of the region source, or an existing screen, with every named use case also listed in `offers`.

**Rationale:** A slot naming a missing use case, a missing field, or a missing screen builds a page the product never serves. Listing every named use case in `offers` keeps the authored offers beside the slots that consume them.

**Example:** The Claimwick expense list `columns` name fields of the list query output, `rowOpens` names the expense record screen, and both use cases appear in `offers`, so a column naming a missing field fails the check.

**Checked by:** `litespec model check` reports `screen-slot-unresolved` (level S) for a field, use case, or screen in a slot that does not resolve, a use case not in `offers`, a required input of a query beside the region source that the page cannot fill, or a list `primary` command that neither runs in place nor opens a screen in `leadsTo`.

### Keep Each Region Within Its Declared Limit

**ID:** `litespec/core/ui-page-types#keep-each-region-within-its-declared-limit`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each region MUST stay within its declared entry limit, field group limit, and minimum count.

**Rationale:** Limits keep each page readable: a list with nine columns, a record with three side panels, or a one-step wizard each break the layout the page type promises. One checked bound per region holds the line without a reviewer counting.

**Example:** The Claimwick expense list keeps 4 filters and 8 columns at most, a record page keeps 2 sections at most, a form group keeps 6 fields at most, and a wizard keeps at least 2 steps.

**Checked by:** `litespec model check` reports `screen-slot-limit` (level G) for a region over its `max`, a field group over 6 fields, or a region under its `min`.

### State Why for Each Non-Standard Page Type

**ID:** `litespec/core/ui-page-types#state-why-for-each-non-standard-page-type`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each screen on a non-standard page type MUST state in `why` one or two sentences giving the reason no standard page type fits.

**Rationale:** A special page type without a reason reads as preference, and the next team copies it for an ordinary screen. One or two sentences tie the exception to the case that needs it.

**Example:** The library reading room booking names `custom` with a `why` stating that no standard page type puts a drawing first with the basket beside it.

**Checked by:** `litespec model check` reports `screen-reason-missing` (level G) for a non-standard page type with no `why`.

### Keep Why off Each Standard Page Type

**ID:** `litespec/core/ui-page-types#keep-why-off-each-standard-page-type`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** A screen on one of the five standard page types MUST NOT carry `why`.

**Rationale:** A standard page type needs no excuse, and a reason on one invites reasons on all of them. Keeping `why` off standard screens keeps the exception marker where it belongs.

**Example:** The Claimwick expense list carries no `why`, and adding one fails the check.

**Checked by:** `litespec model check` reports `screen-reason-written` (level S) for a `why` on a standard page type.

### Declare Each Custom Layout Where It Belongs

**ID:** `litespec/core/ui-page-types#declare-each-custom-layout-where-it-belongs`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each custom layout MUST live in the place its reuse decides, with a one-screen layout in the screen `custom` entry carrying its `width` and `regions` and a shared layout declared once under `ui.pageTypes.custom`.

**Rationale:** Two homes for one shared layout drift apart, and a named layout with no declaration resolves to nothing. One home per reuse keeps the single-screen case beside its screen and the shared case beside the project file.

**Example:** The library reading room booking carries `custom` with `wide` and its two regions on its own record, while a second shared booking layout lives once under `ui.pageTypes.custom`.

**Checked by:** `litespec model check` reports `screen-custom-invalid` (level S) for `pageType: custom` without `custom.regions`, or a reused custom type not declared in the project file.

### Compose Each Route from Its Screen Page Type

**ID:** `litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Each route MUST compose the page type its screen record names and fill only that page type regions, including routes with parameters.

**Rationale:** A route composing another layout than its screen record splits the reviewed record from the served page. Parameters change the address shape, not the layout, so the same page type covers `/expenses/{id}` and `/expenses`.

**Example:** The `/expenses` route composes `ListPage` from the expense list screen, and an `/expenses/{id}` route composing another type for the same record screen fails the check. A route of a `custom` screen composes when its root element is the package `CustomPage` frame holding the regions it builds from package parts, or a component the screen's custom regions name, as a library reading-room seat map is.

**Checked by:** `litespec model check` reports `route-page-type-drift` (level S) for a route file that does not compose the page type its screen names, including routes with parameters.

### Draw Each Slot Field from Its Region Source

**ID:** `litespec/core/ui-page-types#draw-each-slot-field-from-its-region-source`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each slot field MUST come from the query or command of the region named in `of`, with a custom region naming its source in `from`.

**Rationale:** A slot reading fields from another use case answers one question twice, and the copies drift apart. Naming the source in `from` only for custom regions keeps the standard regions on their fixed wiring.

**Example:** The Claimwick expense list `columns` name fields of the `query` region use case, and the library reading room `basket` region names its basket query in `from`.

**Reviewed for:** Does every slot field come from the region source its `of` names, and does every custom region name its source in `from`? Check each screen beside the use cases it offers.

### Register Each Shared Custom Page Type Once

**ID:** `litespec/core/ui-page-types#register-each-shared-custom-page-type-once`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** Each shared custom page type MUST declare a `Page` suffixed `name` with `why`, `width`, and `regions` once under `ui.pageTypes.custom`, with each screen naming it in `pageType` and each route written by hand.

**Rationale:** A shared layout declared on every screen that uses it copies the region map into each record, and the copies drift. One declaration beside the project file gives every screen the same regions.

**Example:** Two library screens booking different rooms name one `ReadingRoomPage` declared once under `ui.pageTypes.custom`, with both routes written by hand.

**Reviewed for:** Does every shared custom page type live once under `ui.pageTypes.custom` with its `name`, `why`, `width`, and `regions`, and does every screen using it name it in `pageType`? Check the project file beside the screens.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-page-types#fill-only-regions-the-page-type-defines`, `litespec/core/ui-page-types#fill-every-required-region`, `litespec/core/ui-page-types#resolve-every-slot-reference-against-its-source`, `litespec/core/ui-page-types#keep-why-off-each-standard-page-type`, and `litespec/core/ui-page-types#compose-each-route-from-its-screen-page-type`.

```yaml
type: screen
id: screen/claimwick-app.expense-list
title: Expense List
route: /expenses
pageType: ListPage
job: The employee scans the list for one expense, opens it to read or act on it, or starts a new one.
offers:
  - use-case/spending.list-expenses
  - use-case/spending.submit-expense
slots:
  query: use-case/spending.list-expenses
  primary: use-case/spending.submit-expense
  filters: [state]
  columns:
    - field: submittedAt
      as: date
    - field: amount
      as: money
    - field: state
      as: stateBadge
  rowOpens: screen/claimwick-app.expense-record
  empty: The list is empty. Start a new expense to submit your first receipt.
states:
  - name: Loading
    shows: The rows show as placeholders while the list loads.
```

The screen fills only `ListPage` regions, fills every required one, resolves each reference against the offered use cases, carries no `why`, and its `/expenses` route composes `ListPage`.
This informative example demonstrates `litespec/core/ui-page-types#state-why-for-each-non-standard-page-type` and `litespec/core/ui-page-types#declare-each-custom-layout-where-it-belongs`.

```yaml
pageType: custom
why: Booking a reading room seat needs the seat map as the main region with the basket beside it, and no standard page type puts a drawing first.
custom:
  width: wide
  regions:
    - name: seatMap
      holds: drawing
      component: SeatMap
    - name: basket
      holds: outputFields
      from: use-case/reading-room.read-basket
      fields: [selectedSeats, total]
```

The library reading room booking states why no standard page type fits and carries its own `width` and `regions` on its record, since no other screen shares the layout.
