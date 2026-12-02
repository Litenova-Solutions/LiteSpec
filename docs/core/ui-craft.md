# User Interface Craft and Interaction Contracts

**Stack:** any

**Concern:** frontend-ui

People trust a product whose controls, surfaces, and overlays behave the same on every route. This page is for teams that build screens on browser or device frontends. An affordance that appears on one list and vanishes on the next teaches the reader to distrust both, so six permanent contracts fix pointer behavior, surface hierarchy, list footers, detail containment, overlay order, and tab authority with header anatomy. The [information architecture page](ui-ia.md) states the sitemap and the locked archetypes these contracts refine, and the [verification page](ui-verification.md) states the sensors that check them.

## Concepts

### Universal Laws and Configurable Policies

Some interface rules hold for every web product, and some vary by product kind. The universal laws apply with no setting: no overlapping elements or chart labels, a minimum control gap, consistent surface radii, readable button contrast, a pointer cursor on enabled controls, no doubled tab borders, flush table footers, a tab bar that stays in place when the active tab changes, overlays that open centered and release scroll and focus on dismissal, one `h1` per route, and motion that honors `prefers-reduced-motion`. A route that breaks one fails the audit.

The LiteSpec UI package fixes how pages are drawn: header anatomy, surface style, dialog button order and motion. A project states only what concerns what its pages say, in `.litespec/project.yaml` under `ui:`: copy casing and destructive verbs. Claimwick sets copy casing to `sentence-case` for its employee screens.

### Pointer Affordance, Icons, and Copy Casing

Every enabled control that responds to a pointer shows it. Buttons, tabs, links, and clickable rows render `cursor: pointer`, and disabled controls render `cursor: not-allowed`, so the reader knows before clicking what will answer. Destructive commands carry the danger or destructive tone and never a gray outline that reads as secondary.

Copy casing is a consumer setting under `ui.copy.casing` with two checked values, `sentence-case` (the default) or `title-case`, plus `none`. One choice applies to every heading, label, tab, and button in the product, and languages where title case is orthographically invalid (`nl`, `fr`, `es`, `it`, `pt`, `sv`, `da`, `nb`) always use `sentence-case`. Claimwick selects `sentence-case`, and its expense list, expense detail, and settings routes all render "New expense" rather than mixing "New Expense" with "New expense".

### Surface Levels, Semantic Tones, and Scrollbars

A product holds four distinct surface levels that read in both light and dark modes: the `page` canvas, `layer-1` cards, `layer-2` nested groups, and the `group-band` strip that separates grouped rows. Each level differs in fill or border from its neighbors, so a reader can tell at a glance which surface owns a control. Claimwick renders its expense detail page canvas, record card, payment group, and grouped ledger band as four visibly distinct levels in both modes.

Semantic tones carry fixed meanings and always pair with a 16px icon: `info` explains, `positive` confirms, `caution` warns, and `destructive` marks irreversible harm. Color never works alone; the icon keeps the meaning when color vision or mode changes it. Claimwick pairs its over-limit warning with a 16px caution icon beside the policy text. Scrollbars are custom, thin, and non-shifting: they never move content when they appear, and page scrolling stays natural without trapped inner regions.

### List Structure, Counts, and Pagination

A list route reads as one calm card. Tabs sit on a single 1px hairline with zero double borders where the tab strip meets the card. The filter toolbar holds search and filters only and shows no result counts, so counts cannot go stale beside live filters. Grouped rows sit in distinct compact group bands that read as sets without nested cards.

The table footer is flush: the visible item range and total count sit left, pagination sits right, and zero empty gap hangs below the footer. The page scrolls naturally with no trapped inner vertical scroll container around the table. Claimwick's expense list shows one hairline under its status tabs, a count-free filter toolbar, compact group bands per policy, and a flush footer with the visible item range on the left and pagination on the right.

### Detail Section Containment

Every section of a record detail sits inside a `SectionCard` or `Surface`: key-value lists, forms, and ledger tables each render on a card, never floating naked on the page canvas. Containment tells the reader where one facet ends and the next begins, and it gives each facet one place for its heading, content, and actions. Irreversible actions inside a section use the danger tone and open a confirmation dialog before they run. Claimwick's expense detail renders Overview facts, the edit form, and the payments ledger each inside its own `SectionCard`, and voiding a payment asks for confirmation from a danger-toned button.

### Overlay Action Order

Every `Dialog` and `SideSheet` orders its footer the same way: `Cancel` on the left and the primary submit on the right. One order across every overlay means the reader's hand learns where safety and commitment sit. Whether a task opens in a dialog, a side panel, or a dedicated page follows the task-semantic container rules on the [information architecture page](ui-ia.md). Claimwick's invite-member dialog shows Cancel on the left and Send invite on the right.

### Content and Composition

Every route reuses the same shared components, and every value those components show varies in length, language, and state. One fact list shows a short code on one route and a long project name on another, one amount renders for readers in different regions, and one record carries its status from submission to reimbursement. Composition is the set of choices that keeps those variations readable: layouts that answer to the container, one locale for every figure, each fact in one place, help beside its subject, single items joined to a neighbor, one color per series, and one anatomy for every card kind.

Claimwick's expense screens show the pattern. The expense list and the expense record share one fact list and one card, the amounts and dates render through the locale the frame derives from the reader, the submitted state sits beside the title and never again in a lead, the receipt hint sits beside the receipt field, and the spending report draws each category in its own color with a table beside the chart. A patron's borrow screen follows the same pattern with holds and due dates.

The [locale page](locale.md) owns the locale decision, the catalogs, and the formatters this composition reads, and the [information architecture page](ui-ia.md) owns the archetypes and slots the cards fill. The [verification page](ui-verification.md) owns the sensors and the critic that judge the result. This page states only what each component and route holds.

## Standards

### Restore Pointer Affordance and Consistent Casing

**ID:** `litespec/core/ui-craft#restore-pointer-affordance-and-consistent-casing`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every enabled button, tab, link, and clickable row MUST render `cursor: pointer`, every disabled control MUST render `cursor: not-allowed`, all product copy MUST follow the single configured `ui.copy.casing` value of `title-case` or `sentence-case`, and every destructive command MUST use the danger or destructive tone and MUST NOT render as a gray outline.

**Rationale:** A missing pointer hides what answers a click, and two casings on two routes read as two products. Destructive work in a gray outline reads as safe, which is the most costly misread on the page. One cursor rule, one casing value, and one danger tone keep commitment visible before the click.

**Example:** Claimwick sets `ui.copy.casing` to `sentence-case`, so its expense list, expense detail, and settings routes all render "New expense". Its enabled approve buttons and expense rows show the pointer cursor, its disabled submit shows `not-allowed`, and deleting an expense uses the destructive tone, never a gray outline.

**Checked by:** `litespec ui audit` reports `control-cursor-missing` (sensor `cursorPointer`), `copy-casing-invalid` (sensor `casingConsistency`), and `destructive-action-tone-invalid` (sensor `destructiveActionTone`) for any route with a missing pointer cursor, mixed casing, or a destructive command outside the danger tone. The cursor rule is universal; casing follows `ui.copy` and destructive tone follows `ui.actions`.

### Separate Surface Levels and Semantic Tones

**ID:** `litespec/core/ui-craft#separate-surface-levels-and-semantic-tones`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A product MUST render four distinct surface levels (`page`, `layer-1`, `layer-2`, `group-band`) in both light and dark modes, MUST pair each semantic tone (`info`, `positive`, `caution`, `destructive`) with a 16px icon, and MUST use custom thin scrollbars that never shift content when they appear.

**Rationale:** Four levels give every control one visible owner, and the pairing rule keeps tone meaning intact when color alone cannot carry it. A shifting scrollbar moves the page under the reader at the moment of reading. Distinct levels, paired tones, and steady scrollbars keep hierarchy legible in both modes.

**Example:** Claimwick renders its expense detail page canvas, record card, payment group, and grouped ledger band as four distinct levels in light and dark modes. Its over-limit notice pairs the caution tone with a 16px icon, and its thin scrollbars never shift the table when they appear.

**Checked by:** `litespec ui audit` reports `surface-radius-invalid` (sensor `radiusConsistency`) and `button-contrast-failed` (sensor `buttonContrast`) for any route with mixed surface radii or weak button contrast, and `litespec ui review --since <base>` scores surface hierarchy, tone and icon pairing, and scrollbar behavior against the locked golden baseline and files defect tickets for levels that merge or tones without icons..

### Place List Counts and Pagination in the Table Footer

**ID:** `litespec/core/ui-craft#place-list-counts-and-pagination-in-the-table-footer`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A list route MUST render a single 1px hairline under its tabs with zero double borders, MUST keep its filter toolbar free of item counts, MUST render grouped rows in distinct compact group bands, MUST close its table with a flush footer carrying the visible item range and total count on the left and pagination on the right with zero empty bottom gap, and MUST scroll naturally with no trapped inner vertical scroll container.

**Rationale:** A double border reads as a layout fault, a count in the filter bar goes stale beside live filters, and an empty gap below the footer reads as missing content. Counts and pagination belong to the table footer, where the reader checks what the query returned. One hairline, one count-free toolbar, and one flush footer keep the list calm.

**Example:** Claimwick's expense list renders one 1px hairline under its status tabs, a filter toolbar with search and filters and no counts, compact group bands per policy, and a flush footer with the visible item range on the left and pagination on the right. The page scrolls naturally with no trapped inner region.

**Checked by:** `litespec ui audit` reports `tab-border-duplicate` (sensor `noDoubleBorders`) and `table-footer-gap-invalid` (sensor `noTableBottomGap`) for any route with stacked tab borders or an empty gap below the table footer. Both rules are universal.

### Contain Record Detail Sections in Surfaces

**ID:** `litespec/core/ui-craft#contain-record-detail-sections-in-surfaces`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every record detail section, including each `KeyValueList`, form, and ledger table, MUST sit inside a `SectionCard` or `Surface` and MUST NOT float naked on the page canvas, and every irreversible action MUST use the danger tone and open a confirmation dialog.

**Rationale:** A naked section has no visible owner, so facts from two facets blur into one block. Containment gives each facet one heading, one body, and one place for its actions. An irreversible action without a danger tone and a confirmation reads as reversible until it runs.

**Example:** Claimwick's expense detail renders its Overview facts, its edit form, and its payments ledger each inside its own `SectionCard`. Voiding a payment uses the danger tone and opens a confirmation dialog before the write runs.

**Checked by:** `litespec ui audit` reports `section-surface-missing` (sensor `noUncardedContent`) and `destructive-action-tone-invalid` (sensor `destructiveActionTone`) for any detail section outside a surface or any irreversible action outside the danger tone with confirmation. The destructive verbs come from `ui.actions`.

### Keep Overlay Actions and In-Place Creation Consistent

**ID:** `litespec/core/ui-craft#keep-overlay-actions-and-in-place-creation-consistent`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every `Dialog` and `SideSheet` MUST place `Cancel` on the left and the primary submit on the right, and container choice for create, edit, and review tasks MUST follow the task-semantic container rules on the information architecture page.

**Rationale:** One button order lets the reader reach safety and commitment without reading twice, while matching the container to the task's complexity keeps simple actions in place and gives multi-field or preview-heavy work a full route.

**Example:** Claimwick's invite-member dialog places Cancel on the left and Send invite on the right.

**Checked by:** `litespec ui audit` reports `overlay-button-order-invalid` (sensor `overlayButtonOrder`) for any dialog or sheet with Cancel and primary out of order or missing.

### Enforce Top-Down Tab Authority and Header Anatomy

**ID:** `litespec/core/ui-craft#enforce-top-down-tab-authority-and-header-anatomy`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A route with peer tab views MUST place its tab strip directly under the header and any toolbar shared by every tab and above any content that changes per tab, the header actions cluster MUST hold only actions of uniform height with the primary rightmost, and badges and help MUST sit beside the title outside the actions cluster.

**Rationale:** Tabs state the peer views of one job, so the strip belongs to the route frame, not to one tab body. A strip that moves between tabs forces the reader to find it again, and actions that change per tab hide the primary behind the selection. Badges and help describe the record, so they sit with the title where the reader looks for state, while the actions cluster keeps one height and one primary position across tabs.

**Example:** Claimwick's expense list shows `All`, `Submitted`, and `Approved` tabs in one strip under the header and the shared filter toolbar, above the per-tab expense rows, so switching tabs never moves the strip. Its header carries a uniform-height actions cluster with the `Submit Expense` primary at the configured rightmost position, while the policy badge and help sit beside the title.

**Checked by:** `litespec ui audit` reports `tab-position-invalid` (sensor `tabLayoutJump`) and `header-anatomy-invalid` (sensor `headerAnatomy`) for any route whose tab strip moves between tabs or whose header breaks the anatomy rule..

### State Task-Critical Facts on the Page

**ID:** `litespec/core/ui-craft#state-task-critical-facts-on-the-page`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Every fact a person needs to finish the task MUST sit on the page itself, never only in a tooltip or popover.

**Rationale:** A tooltip hides the number the decision depends on behind a hover the reader may never try. A fact on the page is found by reading; a fact in a tooltip is found only by hovering. Task-critical facts on the page keep the task finishable without discovery.

**Example:** Claimwick states the payable total and the receipt requirement on the expense form itself. The popover beside the total carries the rule arithmetic, never the only copy of the amount.

**Reviewed for:** Is every fact the task needs visible on the page without hovering? Tab through the task without opening a tooltip or popover.

### Select Layout from the Container, Not the Content

**ID:** `litespec/core/ui-craft#choose-layout-from-the-container-not-the-content`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A shared component MUST choose its layout from the width of its container, never from the length or content of a value, and wrap text only at word boundaries.

**Rationale:** A component that sizes from its value breaks when the value changes: a long name stretches the row and a short code collapses it, so two routes showing the same component read as two designs. A container-sized layout holds steady while values vary, and word-boundary wrapping keeps every value readable at narrow widths.

**Example:** Claimwick's expense fact list draws its columns from the card width, so a long project name and a short policy code render in the same columns. The name wraps only at word boundaries and never one syllable per line.

**Checked by:** `litespec ui audit` reports `text-wrap-invalid` (sensor `textWrapsPerCharacter`) for any value that wraps mid-word.

### Format Values Through One Provided Locale

**ID:** `litespec/core/ui-craft#format-values-through-one-provided-locale`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every field and figure MUST format dates, numbers, and amounts through one locale that the frame derives from the reader's language and the product's region, never through the browser default.

**Rationale:** The browser default follows the machine, not the reader: a shared workstation formats day-month for one reader and month-day for the next, and one of them misreads the date. One provided locale keeps every date order, decimal mark, and currency with the reader and the product. The [locale page](locale.md) owns the locale decision and the catalogs behind it.

**Example:** Claimwick derives one locale from the reader's language and the product's region, so Cara in finance sees the submitted date in day-month order and the total with its EUR currency whatever browser default the machine carries.

**Reviewed for:** Does every date, number, and amount render through the one provided locale with no browser-default formatting? Check each field and figure against the frame locale.

### State Each Fact Once per Screen

**ID:** `litespec/core/ui-craft#state-each-fact-once-per-screen`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST show a status, an amount, or a date in one place on the screen, with no lead restating facts a section below shows.

**Rationale:** A fact in two places splits the reader's trust: when the copies disagree after one update, neither copy reads as current. One home per fact keeps the screen consistent without comparing copies, and a lead that points instead of restating stays short.

**Example:** Claimwick's expense record shows the submitted state once beside the title, and its lead names the claim without restating the state, the total, or the submitted date the Overview section below shows.

**Checked by:** `litespec ui audit` reports `status-text-duplicate` (sensor `repeatedStatusText`) when the status beside the title repeats as a section heading or in the lead. Reviewed for: does any amount or date appear in more than one place on the screen?

### Place Help Beside the Subject It Explains

**ID:** `litespec/core/ui-craft#place-help-beside-the-subject-it-explains`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Help MUST explain the record, section, or field it sits beside, sit in the page header, a section header as an icon trigger whose label is its accessible name, or a field hint, never as a block inside content, with help about another subject left out.

**Rationale:** Help inside content reads as content: the reader studies guidance for one subject while working on another and mistrusts both. Help beside its subject answers the question where it is asked, and help about another subject belongs with that subject or nowhere.

**Example:** Claimwick places its receipt requirement hint beside the receipt field and its per-diem arithmetic in a popover beside the governed total. No screen carries a block of guidance about approvals inside the expense content.

**Reviewed for:** Does every help text explain the record, section, or field it sits beside from a header, a section header icon trigger, or a field hint, with no help block inside content? Check each help text beside its subject.

### Draw Each Series in Its Own Color

**ID:** `litespec/core/ui-craft#encode-a-series-in-chart-colour`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A chart MUST draw one series in one color, with no position taking a color of its own.

**Rationale:** Color answers which series a mark belongs to: when each bar of one series takes a different color, the reader reads positions as series and compares what was never meant for comparison. One color per series keeps the legend true across the chart.

**Example:** Claimwick's spending report draws each expense category in its own color across months, so travel reads as travel in every month. No month takes a color of its own.

**Reviewed for:** Does every chart draw one series in one color with no position carrying a color of its own? Check each chart beside its legend.

### Share One Section Anatomy

**ID:** `litespec/core/ui-craft#share-one-section-anatomy`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every card kind MUST share one header anatomy of minimum height, side padding, title size, description, and rule and one body padding, with cards placed side by side starting on one top edge.

**Rationale:** Cards of different heights, paddings, and title sizes read as different ranks: the reader promotes the taller card and skips the shorter one. One header anatomy and one body padding keep every kind at the same rank, and one shared top edge keeps side-by-side cards in one row.

**Example:** Claimwick's expense record gives its Overview, form, and payments cards one header height, one title size, and one body padding. Cards placed side by side start on one top edge.

**Checked by:** `litespec ui audit` reports `section-top-invalid` (sensor `sideBySideTopEdge`) for cards placed side by side that start on different top edges.

### Keep One Component per Job

**ID:** `litespec/core/ui-craft#keep-one-component-per-job`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A shared component package MUST offer exactly one component for each job, with a change that adds a component for a job an existing component serves removing the older one in the same change.

**Rationale:** Two components for one job drift apart: one learns the new tone and the other keeps the old, and each route picks by habit instead of by rule. One component per job keeps every route on the same shape, and removing the older one in the same change leaves no route a quiet second choice.

**Example:** Claimwick's shared package offers one button for submitting an expense. A change that adds a replacement submit button removes the older button in the same change, so no route keeps both.

**Reviewed for:** Does the shared package offer exactly one component for each job, with every superseded component removed in the change that replaced it? Check the package beside the jobs its components serve.

## Conventions

### Merge a Single-Item Section into Its Neighbor

**ID:** `litespec/core/ui-craft#fold-a-single-item-section-into-its-neighbour`

**Strength:** default

**Applies to:** artifact: route

**Default:** A card that holds a single control or a single fact joins a neighboring card.

**Replacement:** A project keeps the single-item card and records the reason beside the route that holds it.

**Rationale:** A card exists to group related items: a card with one item spends a header, a frame, and a row of space on grouping nothing. Joining the item to a neighboring card keeps the route calm, and the recorded reason shows where a lone card is a deliberate choice.

**Example:** The library product joins the single renewals control on a book detail into the neighboring loan card instead of framing it alone.

**Reviewed for:** Does every card hold more than one item or record why it stands alone? Check each single-item card beside its route.

## Reference Example

This informative example demonstrates `litespec/core/ui-craft#place-list-counts-and-pagination-in-the-table-footer` and `litespec/core/ui-craft#contain-record-detail-sections-in-surfaces`.

Claimwick's expense list renders one 1px hairline under its status tabs, a count-free filter toolbar, compact group bands per policy, and a flush footer with the visible item range on the left and pagination on the right. Its expense detail renders Overview facts, the edit form, and the payments ledger each inside its own `SectionCard`, and places Cancel on the left and the primary submit on the right in every dialog.
