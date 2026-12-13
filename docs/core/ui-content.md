# User Interface Content Rules

**Stack:** any

**Concern:** frontend-ui

This page states framework-agnostic content rules every route follows: which facts appear, each fact appears once, help sits beside its subject, every figure uses one locale, shared components receive caller labels and formatted values, chart series stay separate by one color per series, and product copy keeps consistent casing. It is for teams building browser or device frontends and chooses no rendering library, component package, styling token system, or layout.

A project states its content choices in `.litespec/project.yaml` under `ui.copy`. The [information architecture page](ui-ia.md) states the sitemap and screen archetypes, the [locale page](locale.md) owns locale catalogs, and the [verification page](ui-verification.md) states the checks that judge the result.

## Concepts

### Content Rules, Not Rendering Rules

Content rules hold for what a page says or does: the facts on the page, each fact stated once, help beside its subject, one locale for every figure, one color per chart series, and consistent copy casing. Rendering rules such as component choice, header shape, surface style, tab position, dialog button order, motion timing, and layout belong elsewhere. A route that breaks a content rule on this page fails the content check or the content review named under that rule.

### Content That Survives Varying Values

Every value a screen shows varies in length, language, and state. One fact list shows a short code on one route and a long project name on another, one amount renders for readers in different regions, and one record carries its status from submission to reimbursement. The content choices that keep those variations readable are one locale for every figure, each fact in one place, help beside its subject, and one color per series.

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

**Reviewed for:** Does any status, amount, or date appear in more than one place on the screen, or does the lead restate facts a section below shows? Check the title, lead, and every section.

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

**Statement:** Every field and figure, in a route or a shared component, MUST format dates, numbers, and amounts through one locale that the frame derives from the reader's language and the product's region and never through the browser default, taking pre-formatted strings or an explicit `locale` prop rather than formatting from a currency or locale literal the component owns.

**Rationale:** The browser default follows the machine, not the reader: a shared workstation formats day-month for one reader and month-day for the next, and one of them misreads the date. One provided locale keeps every date order, decimal mark, and currency with the reader and the product. The [locale page](locale.md) owns the locale decision and the catalogs behind it.

**Example:** Claimwick derives one locale from the reader's language and the product's region, so Cara in finance sees the submitted date in day-month order and the total with its EUR currency whatever browser default the machine carries.

**Reviewed for:** Does every date, number, and amount render through the one provided locale with no browser-default formatting, and does any shared component format from a currency or locale literal it owns? Check each field and figure against the frame locale.

### Receive Labels and Formatted Values from the Caller

**ID:** `litespec/core/ui-content#receive-labels-and-formatted-values-from-the-caller`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A shared component MUST receive its visible chrome text through explicit label props with plain defaults and its amounts, counts, and totals as pre-formatted strings or under an explicit `locale` prop, owning no translation, currency literal, or locale literal for text its caller localizes.

**Rationale:** A shared component that owns its wording or its currency formatting breaks every localized caller at once: the caller must edit the component to translate one button or to show its own currency. Labels and formatted values passed by the caller keep one component usable in every language the product declares, and plain defaults keep an unlocalized caller working without extra props.

**Example:** Claimwick passes its language dictionary labels and its pre-formatted totals, such as the payable total with its currency, into its shared table and frame components; the components own no currency literal and no product wording, so the same components serve its English and Dutch routes.

**Reviewed for:** Does any shared component own a translation, currency literal, or locale literal for caller-localized text, or show chrome text no caller label can change? Check each shared component beside its callers in a second language.

### Draw Each Series in Its Own Color

**ID:** `litespec/core/ui-content#draw-each-series-in-its-own-color`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A chart MUST draw one series in one color, with no position taking a color of its own.

**Rationale:** Color answers which series a mark belongs to: when each mark of one series takes a different color, the reader reads positions as series and compares what was never meant for comparison. One color per series keeps the legend true across the chart.

**Example:** Claimwick's spending report draws each expense category in its own color across months, so travel reads as travel in every month. No month takes a color of its own.

**Reviewed for:** Does every chart draw one series in one color with no position carrying a color of its own? Check each chart beside its legend.

### Use Consistent Copy Casing

**ID:** `litespec/core/ui-content#use-consistent-copy-casing`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** All product copy MUST follow the configured `ui.copy` casing for its role and locale, where the base `casing` defaults to `sentence-case` and languages where title case is orthographically invalid (`nl`, `fr`, `es`, `it`, `pt`, `sv`, `da`, `nb`) always use `sentence-case`.

**Rationale:** Two casings on two routes read as two products: the reader cannot tell whether the wording changed or only the styling. One configured casing keeps every heading, label, tab, and button in one voice, and the per-language rule keeps that voice valid where title case cannot apply.

**Example:** Claimwick sets `ui.copy.casing` to `sentence-case`, so its expense list, expense detail, and settings routes all render "New expense" rather than mixing "New Expense" with "New expense".

**Reviewed for:** Does any component or route render mixed casing in product copy? Check each heading, label, tab, and button against `ui.copy`.

## Conventions

None.

## Reference Example

This informative example demonstrates `litespec/core/ui-content#use-consistent-copy-casing`, `litespec/core/ui-content#state-each-fact-once-per-screen`, and `litespec/core/ui-content#place-help-beside-the-subject-it-explains`.

Claimwick's expense list, expense detail, and settings routes all render "New expense" in `sentence-case`. Its expense record shows the submitted state once beside the title, and places the receipt requirement hint beside the receipt field with no block of guidance about approvals inside the expense content.
