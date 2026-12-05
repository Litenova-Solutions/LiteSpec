# User Interface Content Rules

**Stack:** any

**Concern:** frontend-ui

This page states the content rules every route follows: the facts it shows, the help it gives, and the wording and figures it renders. It is for teams that build screens on browser or device frontends. Drawing rules such as header shape, surface style, tab position, dialog button order, motion timing, destructive tone, and table footer shape live in the shared Svelte package, and the gallery proves them. A project states its content choices in `.litespec/project.yaml` under `ui.copy`. The [information architecture page](ui-ia.md) states the sitemap and the page types these rules fill, the [locale page](locale.md) owns the locale decision and the catalogs behind it, and the [verification page](ui-verification.md) states the sensors and the review that judge the result.

## Concepts

### What a Page Says and What the Package Draws

Content rules hold for what a page says or does: the facts on the page, each fact stated once, help beside its subject, one locale for every figure, one color per chart series, and consistent copy casing. Drawing rules hold for how a page is drawn: header shape, surface levels and style, tab position and borders, dialog button order, motion timing, destructive tone, and table footer shape. The package defines the drawing rules once, so every route inherits them without a project setting. A route that breaks a content rule on this page fails the content check or the content review named under that rule.

### Content That Survives Varying Values

Every route reuses the same shared components, and every value those components show varies in length, language, and state. One fact list shows a short code on one route and a long project name on another, one amount renders for readers in different regions, and one record carries its status from submission to reimbursement. Composition is the set of choices that keeps those variations readable: one locale for every figure, each fact in one place, help beside its subject, and one color per series.

Claimwick's expense screens show the pattern. The expense list and the expense record share one fact list and one card, the amounts and dates render through the locale the frame derives from the reader, the submitted state sits beside the title and never again in a lead, the receipt hint sits beside the receipt field, and the spending report draws each category in its own color with a table beside the chart. A patron's borrow screen follows the same pattern with holds and due dates.

## Standards

### State Task-Critical Facts on the Page

**ID:** `litespec/core/ui-content#state-task-critical-facts-on-the-page`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every fact a person needs to finish the task MUST sit on the page itself, never only in a tooltip or popover.

**Rationale:** A tooltip hides the number the decision depends on behind a hover the reader may never try. A fact on the page is found by reading; a fact in a tooltip is found only by hovering. Task-critical facts on the page keep the task finishable without discovery.

**Example:** Claimwick states the payable total and the receipt requirement on the expense form itself. The popover beside the total carries the rule arithmetic, never the only copy of the amount.

**Reviewed for:** Is every fact the task needs visible on the page without hovering? Tab through the task without opening a tooltip or popover.

### State Each Fact Once per Screen

**ID:** `litespec/core/ui-content#state-each-fact-once-per-screen`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST show a status, an amount, or a date in one place on the screen, with no lead restating facts a section below shows.

**Rationale:** A fact in two places splits the reader's trust: when the copies disagree after one update, neither copy reads as current. One home per fact keeps the screen consistent without comparing copies, and a lead that points instead of restating stays short.

**Example:** Claimwick's expense record shows the submitted state once beside the title, and its lead names the claim without restating the state, the total, or the submitted date the Overview section below shows.

**Checked by:** `litespec ui audit` reports `status-text-duplicate` (sensor `repeatedStatusText`) when the status beside the title repeats as a section heading or in the lead. Reviewed for: does any amount or date appear in more than one place on the screen?

### Place Help Beside the Subject It Explains

**ID:** `litespec/core/ui-content#place-help-beside-the-subject-it-explains`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Help MUST explain the record, section, or field it sits beside, sit in the page header, a section header as an icon trigger whose label is its accessible name, or a field hint, never as a block inside content, with help about another subject left out.

**Rationale:** Help inside content reads as content: the reader studies guidance for one subject while working on another and mistrusts both. Help beside its subject answers the question where it is asked, and help about another subject belongs with that subject or nowhere.

**Example:** Claimwick places its receipt requirement hint beside the receipt field and its per-diem arithmetic in a popover beside the governed total. No screen carries a block of guidance about approvals inside the expense content.

**Reviewed for:** Does every help text explain the record, section, or field it sits beside from a header, a section header icon trigger, or a field hint, with no help block inside content? Check each help text beside its subject.

### Format Values Through One Provided Locale

**ID:** `litespec/core/ui-content#format-values-through-one-provided-locale`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every field and figure MUST format dates, numbers, and amounts through one locale that the frame derives from the reader's language and the product's region, never through the browser default.

**Rationale:** The browser default follows the machine, not the reader: a shared workstation formats day-month for one reader and month-day for the next, and one of them misreads the date. One provided locale keeps every date order, decimal mark, and currency with the reader and the product. The [locale page](locale.md) owns the locale decision and the catalogs behind it.

**Example:** Claimwick derives one locale from the reader's language and the product's region, so Cara in finance sees the submitted date in day-month order and the total with its EUR currency whatever browser default the machine carries.

**Reviewed for:** Does every date, number, and amount render through the one provided locale with no browser-default formatting? Check each field and figure against the frame locale.

### Draw Each Series in Its Own Color

**ID:** `litespec/core/ui-content#draw-each-series-in-its-own-color`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A chart MUST draw one series in one color, with no position taking a color of its own.

**Rationale:** Color answers which series a mark belongs to: when each bar of one series takes a different color, the reader reads positions as series and compares what was never meant for comparison. One color per series keeps the legend true across the chart.

**Example:** Claimwick's spending report draws each expense category in its own color across months, so travel reads as travel in every month. No month takes a color of its own.

**Reviewed for:** Does every chart draw one series in one color with no position carrying a color of its own? Check each chart beside its legend.

### Use Consistent Copy Casing

**ID:** `litespec/core/ui-content#use-consistent-copy-casing`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** All product copy MUST follow the configured `ui.copy` casing for its role and locale, where the base `casing` defaults to `sentence-case` and languages where title case is orthographically invalid (`nl`, `fr`, `es`, `it`, `pt`, `sv`, `da`, `nb`) always use `sentence-case`.

**Rationale:** Two casings on two routes read as two products: the reader cannot tell whether the wording changed or only the styling. One configured casing keeps every heading, label, tab, and button in one voice, and the per-language rule keeps that voice valid where title case cannot apply.

**Example:** Claimwick sets `ui.copy.casing` to `sentence-case`, so its expense list, expense detail, and settings routes all render "New expense" rather than mixing "New Expense" with "New expense".

**Checked by:** `litespec ui audit` reports `copy-casing-invalid` (sensor `casingConsistency`) for any route with mixed casing. Casing follows `ui.copy`.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-content#use-consistent-copy-casing`, `litespec/core/ui-content#state-each-fact-once-per-screen`, and `litespec/core/ui-content#place-help-beside-the-subject-it-explains`.

Claimwick's expense list, expense detail, and settings routes all render "New expense" in `sentence-case`. Its expense record shows the submitted state once beside the title, and places the receipt requirement hint beside the receipt field with no block of guidance about approvals inside the expense content.
