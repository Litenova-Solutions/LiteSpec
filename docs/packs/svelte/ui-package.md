# Svelte UI Package

**Stack:** svelte
**Concern:** frontend-ui

A Svelte frontend builds every route from upstream primitives and small copied UI Registry items with its theme in one stylesheet. This page is for developers who install the primitives, define the theme, copy UI Registry items, and keep routes inside the import boundary. A wrapper package around upstream code drifts on the next release, and a second theme source splits the product into two looks. The [UI Patterns](../../core/ui-patterns.md) page states the screen and component patterns these UI Registry items implement.

## Concepts

### Where Upstream Primitives Live

A Svelte frontend installs upstream shadcn-svelte v1 primitives verbatim into its own component tree with the UI Registry install command, with no wrapper package between routes and the installed output. The manifest pins the upstream release in `uiBaseline`. Near-upstream code merges cleanly on each release, while a forked input internal multiplies upgrade cost and hides intent from review.

The starter and the UI Registry Preview carry the same 44 upstream primitives, pinned at shadcn-svelte 1.8.2. They include `accordion`, `avatar`, `field`, `radio-group`, `range-calendar`, `scroll-area`, `sonner`, `switch`, `toggle`, `toggle-group`, `pagination`, `item`, `button-group`, and `native-select`, which UI Registry items build on. Each matches its upstream source in the `nova` style, with the registry command's substitutions applied, except `card-header`. The `sonner` primitive imports the `svelte-sonner` package.

### How the Theme Reaches the Page

The application stylesheet defines the light and dark OKLCH palette with one inline theme mapping beside mode-watcher, and every primitive reads those values. One stylesheet gives the brand one home, so no route or component names a raw color, radius, or font. The Claimwick console defines its light and dark values once in its application stylesheet, and every route reads the same values through the primitives.

### Which UI Registry Items LiteSpec Ships

Only an item that owns stateful behavior or a strict cross-screen invariant earns a place beside the primitives, and each UI Registry item carries one named job. The table below names each UI Registry item with its registry name and its job, and the Svelte UI Registry publishes copy-in source for the same set at `registry/registry.json` so a team starts from proven code and owns the copy after it lands. The UI Registry also ships the pure table helpers as `litespec-table-helpers` and the client table query beside the UI Registry items, and items that sort, group, summarize, or page loaded rows share those helpers instead of each writing its own copy.

| Group | UI Registry Item | Registry Name | One job |
|:---|:---|:---|:---|
| Application Shells | AppShell | `litespec-shell-sidebar` | Sidebar shell with one main landmark, breadcrumbs, current path, palette trigger, theme toggle, skip link, and navigation badges |
| Application Shells | ShellTopbar | `litespec-shell-topbar` | Topbar shell with horizontal navigation, skip link, and theme toggle |
| Application Shells | PublicShell | `litespec-public-shell` | Shell of an anonymous or customer-facing page: a skip link, a header with brand, navigation with the current link marked, and actions, one main region at the frame or form-body width, and a footer of legal links, with no sidebar. Navigation wraps below 40rem and never sits behind a menu button. Optional `banner`, `locale` and `footer` snippets supply top notices, locale controls and legal links. Setting `embedded` omits the outer chrome for an iframe embed while keeping inherited theme tokens, and the shell holds no hardcoded colors, so tenant theme variables flow by inheritance from the nearest ancestor. Owned by the public-surfaces extension |
| Application Shells | AuthPage | `litespec-auth-page` | Auth page template: one centered card with one h1, the sign-in fields with their autocomplete values and a password reveal toggle, an error summary that takes focus, a refusal sentence, and a recovery link; a `providers` snippet draws provider buttons above the credential form and a `body` snippet replaces the credential form and its submit region; states ready, submitting, refused, error and forbidden |
| Page Layouts | PageFrame | `litespec-page-frame` | Page header with one heading, description, back link, badge, actions, and tabs, plus a state surface for ready, loading, empty, error, signed out, no business, and forbidden, with the guard action of the drawn guard state; the header command cap counts `data-command` markers and warns in development only; no width option |
| Page Layouts | FormPage | `litespec-form-page` | Form page template: a header, an error summary that takes focus, field groups whose controls come from each record type, an optional review, one submit per submitted command with secondary commands, where `forms` lists every submitted command and `commandId` selects the one drawn, and an unsaved-changes guard; states ready, submitting, refused, error, and forbidden; the body is capped at the form width |
| Page Layouts | ReportPage | `litespec-report-page` | Report page template: a header with one command zone and the export buttons, the parameters applied on Apply, with an optional period picker for two date parameters, the results as a table with a totals row drawn from the rows or as a report tree with exact subtotals, a summary region for charts and figures, a section for charts and breakdowns, and the states ready, loading, empty, refused, error, and forbidden; print hides the parameters and exports; no width option |
| Page Layouts | ListPage | `litespec-list-page` | List page template: one command zone in the header, a toolbar with the filters and the count, the rows as a table drawn from the column kinds, a summary above the table, a bulk bar, and a pager shown past one page or a Show more control under cursor paging (`onLoadMore` and `hasMore`) in its place; toolbar search binds through `searchValue` and `onSearch` or a route-drawn `search` snippet; states ready, loading, first-use, no-results, error, and forbidden; no width option |
| Page Layouts | HomePage | `litespec-home-page` | Home page template: one command zone in the header, attention chips and the queues that need the person first, a banner, summary figures in one metric strip, and content as cards of equal height; states ready, loading, empty, error, and forbidden; no width option |
| Page Layouts | WizardPage | `litespec-wizard-page` | Wizard page template: the header with a back link, one step list, one step's fields drawn through the form fields or the step's own content, a review of the answers with change links before the last command, one primary command per step, where a step names its submitted command through `commandId` among the contract `forms`, and the unsaved-changes guard; states ready, loading, submitting, refused, error, and forbidden; no width option |
| Page Layouts | DetailPage | `litespec-detail-page` | Record page template: the header with the record title, one status and one command zone; the facts from the read query; the document beside the facts on wide containers; the activity; a master pane beside the record for list-detail with a narrow switch at `@lg:`; states ready, loading, not-found, forbidden, error, and refused; no width option |
| Page Layouts | WorkbenchPage | `litespec-workbench-page` | Workbench page template: the header with one status and the commands that are not decisions, modes as pressed toggle buttons when given, the record's facts and document as the evidence, and one decision chosen at a time beside it (the aside on wide containers, after the evidence on narrow ones) with its fields and one primary action; a decision with no fields asks first when its copy gives a confirmation; a decisions-only workbench with no facts draws no fact list; states ready, loading, not-found, forbidden, refused, submitting, and error; no width option |
| Page Layouts | SettingsPage | `litespec-settings-page` | Settings page template: a header, a section rail, and one section per command, each with its own draft, Save and messages; a boolean applies at once through a Switch unless its section saves all its fields; states ready, loading, submitting, refused, error, and forbidden; the leave guard asks while a section is changed; no width option |
| Page Layouts | OutcomePage | `litespec-outcome-page` | Outcome page template: a tone mark with an icon and text, the one h1 stating what happened, a description, reference facts, and the next commands with one primary; loading, not-found and error states |
| Page Layouts | LandingPage | `litespec-landing-page` | Landing page template: the product name as the one h1, one sentence that says what the product is for, and one primary next command with an optional secondary link; ready and error states |
| Page Layouts | UnderlineTabs | `litespec-underline-tabs` | Underline tab row in tabs mode (stock Tabs with panels) or navigation mode (links with `aria-current`) |
| Layout Primitives | Stack | `litespec-stack` | Vertical rhythm with one gap from a spacing role and no margin on any child |
| Layout Primitives | Cluster | `litespec-cluster` | Wrapping inline group for toolbars, chip rows, and action rows, with a gap role and a justify value |
| Layout Primitives | Grid | `litespec-grid` | Equal items that fit as many to a row as a minimum item width allows, with no fixed column count |
| Layout Primitives | Split | `litespec-split` | Main region beside an aside, stacked below a container width of 32 rem, with the aside at the start or the end |
| Layout Primitives | Section | `litespec-section` | Titled region with a heading level taken from its nesting depth, an optional description and actions, and an optional text measure |
| Data Display | DataTable | `litespec-data-table` | Sortable table with column kinds, exact decimal totals, group subtotals, row links, row selection named by row text, inline or menu row actions decided per table, a status column that stays visible, fixed row height by density, an announced error state, a `maxHeight` cap on the scroll region, a `no-data` or `no-match` empty mode with an optional clear-filters action, a `countText` under the table, and a `selectionBar` snippet for the selected rows |
| Data Display | ChartCard | `litespec-chart-card` | Chart with a text alternative and a table view, chart type and view switches as toggle groups, and loading, empty, and error states |
| Data Display | TimeSeriesChart | `litespec-time-series-chart` | Line or area over dated periods, one to three series, a gap policy (a period with no data breaks the line or is run across), a reference line, a text legend, and a table view of every period, with loading, empty, and error states |
| Data Display | FunnelChart | `litespec-funnel-chart` | Horizontal bars of decreasing stage counts, each with its count and its whole-percent share of the stage before and of the first stage as text, with loading, empty, and error states |
| Data Display | Sparkline | `litespec-sparkline` | Inline line of a short series in a 24 px box, with the last value printed beside it and an accessible name giving the first value, last value, and direction |
| Data Display | MetricStrip | `litespec-metric-strip` | Figure list of any count with an optional typed comparison, badges, help text, and a truncate or wrap label mode |
| Data Display | BreakdownList | `litespec-breakdown-list` | Amount breakdown with a share bar per row and an optional prior value with a change badge |
| Data Display | CapacityMeter | `litespec-capacity-meter` | Capacity per entry as a bar of used and held counts, each with its count, room left and a state word beside the bar, grouped under headings with an optional total row, and loading, empty and error states in one frame that keeps its height |
| Input Controls | CheckInPanel | `litespec-check-in-panel` | Door check-in on one phone screen: a manual search field, a camera scan where the browser offers a barcode detector or the route supplies a camera decoder, the last result as a word with an icon, the recent checks and the sync line; a check made offline reads queued in `queue` mode and as a manifest verdict in `offlineMode: 'manifest'` mode. Owned by the check-in extension |
| Workflow and Feedback | SyncStatus | `litespec-sync-status` | Sync state as a word with an icon (online, offline, syncing, failed), the pending count as text, and a Retry button in the failed state. Owned by the check-in extension |
| Data Display | QueueList | `litespec-queue-list` | Work queue in sections shown as tabs, each row with one inline action and the rest in a menu, with per-section loading, empty, and error states |
| Data Display | EmptyState | `litespec-empty-state` | Empty state with a first-use or no-results kind, density variants, an optional icon and description, and an actions slot, built on the stock Empty parts |
| Data Display | TicketView | `litespec-ticket-view` | Printable ticket or receipt of a confirmed thing: a status, its facts through FactList, its reference code as selectable text, and an optional consumer code graphic; a void ticket draws a banner and no graphic, and print hides the actions. Owned by the public-surfaces extension |
| Data Display | FactList | `litespec-fact-list` | Record facts as a label and a value in a description list, formatted by column kind: money and moments by the entry point patterns, a status as a badge, and a missing value as a dash; an optional change link per fact, an anchor or a button |
| Data Display | ReconciliationMatcher | `litespec-reconciliation-matcher` | Statement lines and ledger entries in two lists of toggle rows: a suggested pair for the selected line accepted in one action, an exact split of one line over entries, create and unmatch, and the exact difference of the unmatched amounts; suggestions need the same currency and exact amount |
| Data Display | ReportTree | `litespec-report-tree` | Report tree of hierarchical rows that expand and collapse in a native table with disclosure buttons, each parent with its exact subtotal in the money and quantity columns, a total at the foot, a drill link or button on each leaf, Expand all and Collapse all, `hideZeroRows` for zero leaves, `imbalanceMessage` for a caller-computed imbalance, and loading, empty and error states in one frame |
| Data Display | Money | `litespec-money` | One exact amount with its currency code in the entry point's money pattern, in tabular figures and neutral colour, a dash with a screen reader name for no amount, and a red true minus only under the red pattern |
| Data Display | DocumentViewer | `litespec-document-viewer` | One carried document beside its record in one frame that keeps its height in every state: an image with zoom, a PDF in an object with an Open fallback, a file card for other types, and none, loading, and unavailable states; SVG is a file card, and an address with a script scheme is unavailable |
| Data Display | Timeline | `litespec-timeline` | What happened to one record in order: an ordered list of immutable entries, each with its moment as a time element, its actor, a tone shown as a marker and a word, and an optional detail; optional day groups, a More button that keeps focus on the first new entry, and loading, empty and error states |
| Data Display | CalendarView | `litespec-calendar-view` | Dated items by month, week or agenda in one frame: each day cell names its date and item count and lists its items up to a limit, then a More control that opens the day in the agenda; a multi-day item shows on each day it covers; on a narrow container the agenda replaces the month grid; loading, empty and error states |
| Data Display | StatusBadge | `litespec-status-badge` | Closed state to badge mapping with one icon per state and a truncate or wrap label mode |
| Filters and Pagination | Table Toolbar | `litespec-table-toolbar` | Search, view tabs, faceted and range filters, applied chips, view and export controls, group-by over the whole filtered set, and pagination for table screens; a `chips` snippet draws the applied chips and `activeSecondaryCount` badges the secondary filters control; the range filter applies on Apply |
| Input Controls | Combobox | `litespec-combobox` | Single-select grouped list in a popover with a search field that reports through `onSearchChange` for server search; the label is required and description and error sit in a Field |
| Input Controls | MultiSelectCombobox | `litespec-multi-select-combobox` | Multi-select grouped list with removable badges that collapse past `maxVisibleChips` into one overflow chip, an optional maximum, and an error state; the label is required and sits in a Field |
| Input Controls | DateRangePicker | `litespec-date-range-picker` | ISO date range with presets, a clear control, a caller `error` over the range labels, and a range check, built on popover and range-calendar primitives with Date Input for its ends |
| Input Controls | PeriodPicker | `litespec-period-picker` | Calendar period by month, quarter, fiscal year, year or custom range, with previous and next stepping, the period drawn as text, and an optional comparison period (previous period or same period last year) |
| Input Controls | DateInput | `litespec-date-input` | Typed date entry in the locale's date format or ISO `YYYY-MM-DD`, with an optional calendar popover, min and max bounds, a caller `error` over the invalid label, and an invalid state |
| Input Controls | TimeInput | `litespec-time-input` | Typed time of day, 24-hour or 12-hour, checked on blur or Enter, with optional step buttons that round onto a minute grid; the value is HH:mm |
| Input Controls | DateTimeInput | `litespec-date-time-input` | One moment as a date, a time and a named zone, resolved to an ISO instant with its offset; a gap or an overlap at a clock change is explained, and the overlap choice is asked, not picked |
| Input Controls | MoneyInput | `litespec-money-input` | Typed exact amount in the locale's separators, with the currency's own decimals, the currency code at the end of the field, and a parse error; the amount binds on blur or Enter and is never rounded |
| Input Controls | LineItemsEditor | `litespec-line-items-editor` | Editable table of lines with one stock input per cell, a running exact total or a debit and credit balance in the footer, Remove with Undo on each line, and Add up to a maximum; a native table, not a grid, with Enter in the last cell adding a line |
| Input Controls | PermissionMatrix | `litespec-permission-matrix` | Roles by capabilities as a native table of stock checkboxes, a tri-state box per row and per column, locked cells that cannot change and say why, a read-only mode, and a changes summary; at phone width a role selector with one role's capabilities as a checkbox list |
| Input Controls | FileUpload | `litespec-file-upload` | One file per field, or a queue of files the route owns when it passes `files`, with `multiple` on the picker and `onFilesSelected`, `onRemoveFile` and `onRetryFile` for the queue: a Choose button and a drop area, type and size checks before the upload starts, progress announced at quarters, replace, and remove with Undo; an optional Open action for the held file |
| Input Controls | ImportMapper | `litespec-import-mapper` | Import mapping and review of a parsed CSV file: one native select per field with a sample of its values, then the counts, the errors by row and field linked to the preview, and the first rows as typed; review is held while a required field has no column |
| Input Controls | ConditionBuilder | `litespec-condition-builder` | Segment rule builder: nested groups of conditions joined by all or any, each condition a field, an operator and a value of the field's kind, Remove and Undo, Move up and Move down, a depth and a condition limit with the reason drawn, and a sentence that describes the rule |
| Input Controls | FormFields | `litespec-form-fields` | The fields of a form: one wrapped control per caller input, each drawn with the control its record type and option count give, with its label, hint, and error, a secret text field with its reveal toggle, and a prefix so two forms on one page never share an id |
| Overlays and Commands | ConfirmDialog | `litespec-confirm-dialog` | Standard and destructive confirmation with a typed-name gate for irreversible deletes, pending state, and refusal display; an outside click does not dismiss a destructive confirm |
| Overlays and Commands | CompanionSheet | `litespec-companion-sheet` | Assistant sheet with messages, sourced answers, starter prompts, and ask, stop, and retry controls; the Stop control stays visible while an answer is in flight |
| Overlays and Commands | CommandPalette | `litespec-command-palette` | Searchable command dialog opened by Mod+K, with grouped and recent items, shortcuts, and badges; a shortcut that a browser owns is not shown |
| Overlays and Commands | DetailDrawer | `litespec-detail-drawer` | Right-side sheet for one record with a title, optional status badge, a sized panel (`sm`, `md`, or `lg`), an open-full-page link to the record's canonical detail address, queue navigation through `onPrevious`, `onNext` and `positionLabel`, a `summary` strip under the header, and `preventClose`, which blocks Escape and outside dismissal while the close button still closes |
| Workflow and Feedback | WizardStepper | `litespec-wizard-stepper` | Step list with complete, current, upcoming, error, skipped, and disabled states, one list at every width, a progress bar counted over the same steps, and localized `completedLabel`, `skippedLabel` and `upcomingLabel` state words |
| Workflow and Feedback | ReadinessChecklist | `litespec-readiness-checklist` | Task list with a visible state word per step, a progress bar over the step counts, localized blocking, ready and recommended state words, and an optional dismiss action |
| Workflow and Feedback | AttentionChips | `litespec-attention-chips` | Count chips that link to the lists they count or call a handler, and an optional View all action |
| Workflow and Feedback | ErrorSummary | `litespec-error-summary` | Form error summary: a labelled region with one link to each field that has a message, focused when it appears; a message that names no field is plain text |
| Workflow and Feedback | ReviewAndConfirm | `litespec-review-and-confirm` | Check answers before a final command: each section's answers with a change link per answer, a declaration the reader accepts by confirming, one primary confirm command, a refusal or failed-check alert before the heading, and a pending state that holds a second press |
| Workflow and Feedback | UnsavedChangesGuard | `litespec-unsaved-changes-guard` | Unsaved-changes guard: while the draft differs from its saved value, leaving asks to stay or leave in a dialog, and the browser asks before the tab closes |
| Workflow and Feedback | ActionBannerStrip | `litespec-action-banner-strip` | Tonal banner, as an inline alert or a call-to-action bar, with a title, description, attention-chip pills, and actions |
| Workflow and Feedback | HoldTimer | `litespec-hold-timer` | Countdown of a resource held for the person: the clock as text in a timer that is not live, a phase word, an extend action in the warning window that the item never runs by itself, non-extendable text in words when the route supplies no `onExtend`, an expired state that reports once, and a status region that speaks at the warning threshold, at thirty and at ten seconds, and at expiry. Owned by the public-surfaces extension |
| Headless Library | Hold Timer Helpers | `litespec-hold-timer-helpers` | Pure helpers of the hold timer: the whole seconds left from an expiry and an instant, the phase, the m:ss or h:mm:ss clock, and the four moments a screen reader is told about. Owned by the public-surfaces extension |
| Headless Library | Capacity Helpers | `litespec-capacity-helpers` | Pure helpers of the capacity meter: the state of an entry against its capacity, the room left, whole-percent bar widths, the meter value and the grouping of entries |
| Headless Library | Check-In Helpers | `litespec-check-in-helpers` | Pure helpers of the check-in panel: the normalized code, the queue of checks made offline, the sync summary and the scan support test. Owned by the check-in extension |
| Headless Library | Layout Helpers | `litespec-layout-helpers` | Pure maps from gap, justify, item width, and aside width tokens to static class strings, and the heading level of a nesting depth |
| Headless Library | Money Input Helpers | `litespec-money-input-helpers` | Parse a typed amount into exact decimal text in the currency's decimals, draw an amount for editing in the locale's separator, and compare two amounts by value |
| Headless Library | Line Items Helpers | `litespec-line-items-helpers` | Row model of the line items editor: exact money totals and debit and credit balance, one check per cell, and add, remove, restore and move of lines at their bounds |
| Headless Library | Import Helpers | `litespec-import-helpers` | RFC 4180 CSV reader, the column each field takes by its name or alias, one check per cell by field kind, and the typed preview of the rows |
| Headless Library | Condition Helpers | `litespec-condition-helpers` | Rule tree of the condition builder: operators of each field kind, add, remove, insert, move and match edits that return a new tree, the completeness of each condition, and the sentence that describes a rule |
| Headless Library | Permission Matrix Helpers | `litespec-permission-matrix-helpers` | Grants by capability with the state of each row and column, the toggle, row and column changes that leave locked cells alone, the diff against the saved grants, and the grouping of capabilities |
| Headless Library | Value Format | `litespec-value-format` | Exact money from decimal text in the record pattern, and instants in the record moment pattern, with the zone stated once when a table shares one offset |
| Headless Library | Template Helpers | `litespec-template-helpers` | State tokens, the forced-state address read, the command shape, and the filter control and column priority rules that the page templates read |
| Headless Library | Review and Confirm Helpers | `litespec-review-and-confirm-helpers` | Pure helpers of the review: the sections that hold answers, the change link of each answer, the press guard of confirm, and the text of the one alert |
| Headless Library | Home Page Helpers | `litespec-home-page-helpers` | Text of one summary figure: money by the money pattern, and dates by the day and moment formats |
| Headless Library | Theme Contrast Helpers | `litespec-theme-contrast-helpers` | Contrast guard of a tenant theme: parse a hex color, the WCAG contrast ratio, the check of each pair against the minimum of its role, and a lightness suggestion that reaches it. Owned by the public-surfaces extension |
| Headless Library | Table Helpers | `litespec-table-helpers` | Pure sort, group, summary, and CSV helpers that read column kinds and sum money exactly, plus the client table query for bounded in-memory data |
| Headless Library | Shell Helpers | `litespec-shell-helpers` | Pure helpers for sidebar navigation entries, the shell context key and attention counts |
| Headless Library | Overlay Helpers | `litespec-overlay-helpers` | Pure helpers for confirm-name matching, outside-click dismissal, companion busy state, palette shortcuts and drawer sizes |
| Headless Library | Combobox Helpers | `litespec-combobox-helpers` | Pure helpers for toggling and clearing combobox selections and for error text |
| Headless Library | Chart Helpers | `litespec-chart-helpers` | Pure helpers for chart text alternatives, share and comparison figures, and row action placement |
| Headless Library | Table Toolbar Helpers | `litespec-table-toolbar-helpers` | Pure helpers for range filter checks, filter chips, group-by and offset and cursor page state |
| Headless Library | Fact List Helpers | `litespec-fact-list-helpers` | Pure helpers of the fact list: the text a fact value draws by its column kind, the plain text a status is looked up by, and whether a fact has no value |
| Headless Library | Timeline Helpers | `litespec-timeline-helpers` | Pure helpers of the timeline: sorting entries by instant with an id tie-break, the calendar day of an entry, grouping entries by day, and the index of the first entry drawn after More loads |
| Headless Library | Workflow Helpers | `litespec-workflow-helpers` | Pure helpers for wizard step status and step flow, the review facts of a wizard, progress percentages, readiness counts and pill-to-chip mapping |
| Headless Library | Date Input Helpers | `litespec-date-input-helpers` | Pure helpers for typed date parsing, formatting, bounds, stepping and range order |
| Headless Library | Layout List Detail Helpers | `litespec-layout-list-detail-helpers` | Pure helpers for master and detail pane state and pager visibility |
| Headless Library | Layout Flow Helpers | `litespec-layout-flow-helpers` | Pure helpers for wizard steps, settings sections and home page attention |
| Headless Library | Report Page Helpers | `litespec-report-page-helpers` | Pure helpers of the report page: the report rows converted to a tree with its fault, the period two date parameters hold, the preset that names it, and the picker value a report starts with |
| Headless Library | File Upload Helpers | `litespec-file-upload-helpers` | Pure helpers of the file upload: the checks a file passes before it uploads, the size of an upload rule, the status of one upload, the progress quarters that are announced, and the removal notice with its Undo |
| Headless Library | Document Viewer Helpers | `litespec-document-viewer-helpers` | Pure helpers of the document viewer: the kind a media type draws as, the zoom steps of an image, the size text of a document, and whether a document address is safe to draw |
| Headless Library | Period Helpers | `litespec-period-helpers` | Pure calendar-period arithmetic on YYYY-MM-DD days: the month, quarter, fiscal year or year around a day, stepping a period, the previous or same-last-year comparison, and containment |
| Headless Library | Calendar View Helpers | `litespec-calendar-view-helpers` | Pure helpers of the calendar view: calendar-date arithmetic on YYYY-MM-DD text, the month grid and week of a date, the day an instant falls on in an IANA zone, the items of each day, and the overflow past a day's limit |
| Headless Library | Report Tree Helpers | `litespec-report-tree-helpers` | Pure helpers of the report tree: validation of a flat parent-linked tree, the rows that draw, exact subtotals and totals, expand and collapse sets, and the money of a cell |
| Headless Library | Reconciliation Helpers | `litespec-reconciliation-helpers` | Pure helpers of the reconciliation matcher: suggested pairs by exact amount and currency, the exact split and difference of amounts, and the matches the reader accepts, unmatches and counts |
| Headless Library | Chart Recipe Helpers | `litespec-chart-recipe-helpers` | Pure helpers of the chart recipes: time-series rows and ticks by span, funnel conversion rates in whole percent, sparkline points, and the trend of a series |
| Headless Library | Date Time Helpers | `litespec-date-time-helpers` | Pure helpers for a wall time in an IANA zone: its instant, a gap or an overlap at a clock change, the reverse, the zone offset text, and the 24-hour and 12-hour text of a time |

The table above names each UI Registry item with the behavior that earns its place, grouped by the job a route reaches for first. Date entry is one UI Registry item, DateInput, because typed entry and the calendar are two ways to set one value and share one validation. Combobox chooses one grouped value, MultiSelectCombobox chooses many values shown as removable badges, and DateRangePicker chooses a start and end with presets.

Thirty-five helper modules and one type module sit beside the items. Each is installed with the items that import it, and no route imports one directly: `shell-helpers`, `overlay-helpers`, `combobox-helpers`, `chart-helpers`, `table-helpers`, `table-toolbar-helpers`, `fact-list-helpers`, `workflow-helpers`, `date-input-helpers`, `layout-list-detail-helpers`, `layout-flow-helpers`, `home-page-helpers`, `layout-roles`, `template-helpers`, `money-input-helpers`, `line-items-helpers`, `file-upload-helpers`, `document-viewer-helpers`, `timeline-helpers`, `review-and-confirm-helpers`, `permission-matrix-helpers`, `capacity-helpers`, `period-helpers`, `calendar-helpers`, `condition-helpers`, `report-tree-helpers`, `import-helpers`, `reconciliation-helpers`, `chart-recipe-helpers`, `date-time-helpers`, `report-page-helpers`, `hold-timer-helpers`, `theme-contrast-helpers`, `check-in-helpers`, and `value-format` hold pure functions, and `status-tone` holds the `StatusTone` type that the status badge and the workflow items share.

Eleven page templates draw a page each from the screen contract and the typed data a route passes: ListPage, DetailPage, HomePage, FormPage, WizardPage, SettingsPage, WorkbenchPage, ReportPage, AuthPage, OutcomePage and LandingPage. A route fills a template's inputs instead of hand-drawing the page frame again, and a page that no template fits composes PageFrame with the layout primitives.

A rename-only alias around a primitive never lands here: Alert, Card, Sheet, and semantic description lists compose directly from installed primitives, as the Claimwick console shows on its record and list routes.

### How the Token Block Sets Spacing, Type, and Touch Size

The application stylesheet carries one token block between the markers `litespec-tokens:start` and `litespec-tokens:end`, beside the brand palette. The block defines four spacing roles (`tight` 8 px, `group` 12 px, `section` 24 px, and `page` 16, 24, or 32 px by width), five type roles (`page-title`, `section-title`, `body`, `meta`, and `badge`), two content widths (`frame` at 80 rem and `form-body` at 40 rem), and the touch rule that gives every control a 44 px target below 40 rem. The spacing roles become the utilities `gap-tight`, `gap-group`, `gap-section`, and `p-page`, and the type roles become `text-page-title`, `text-body`, and the rest.

A product sets its colors, radii, and font beside the block and leaves the block alone, so every product spaces and sizes text the same way. The starter and the UI Registry Preview carry the same block, and `litespec-maintain validate` fails when they differ. The block declares the roles with `@theme static inline`, so every role exists as a custom property such as `var(--spacing-group)` even when no class uses it, and the route health sweep reads the roles from those properties.

### How the Layout Primitives Arrange a Page

Stack, Cluster, Grid, Split, and Section arrange content inside a template region, and each takes its gaps only from the spacing roles. Stack lays children in one column, Cluster wraps a row of controls or chips, Grid fits equal items to a minimum width with no fixed column count, Split puts an aside beside the main region and stacks it below a container width of 32 rem, and Section draws a titled group whose heading level follows its nesting depth from `h2` to `h6`.

A page that fits no template is a `custom` page built from the frame and these five. A Claimwick expense list built this way places its status filter chips in a Cluster and its summary figures in a Grid, and its route sets no gap class of its own.

### How a UI Registry Item States Its Usage

Each item in `registry/registry.json` carries a usage contract in `meta` beside its pattern, source, and departures, so a person or an agent chooses an item without opening its source. `litespec ui registry show <name>` prints one contract, `litespec ui registry list` prints the regions and archetypes of every item, and the task packet of a screen lists the items whose archetypes include the screen's archetype.

| Field | Meaning | Values |
|:---|:---|:---|
| `regions` | The template regions the item may occupy | One or more of `attention`, `summary`, `content`, `header`, `toolbar`, `results`, `bulk-bar`, `pager`, `facts`, `document`, `activity`, `refusal`, `error-summary`, `field-groups`, `review`, `actions`, `modes`, `panes`, `decision`, `steps`, `current-step`, `parameters`, `sections`, `section-rail`, `exports`, `form`, `recovery`, `result`, `next`, `lead`, `shell`, or `any` |
| `minContainerWidth` | The narrowest container the item stays usable in | A width token or `none` |
| `ownsChrome` | True when the item draws its own frame because it owns a scroll container or an overlay | `true` or `false` |
| `headingPolicy` | Whether the item draws a heading | `none`, `section`, or `page` |
| `states` | The states the item draws itself | Any of `ready`, `empty`, `loading`, `error`, `forbidden`, `not-found`, `first-use`, `no-results`, `submitting`, or `refused` |
| `archetypes` | The screen archetypes the item serves | Any of the twelve archetypes, `custom` included |
| `extension` | The extension that owns the item, when one does | The name of an extension in `litespec.manifest.yaml` that lists the item in `registryItems`; absent for a core item. `litespec ui registry add` installs an extension item only after the project selects the extension |
| `whenToUse` and `whenNotToUse` | One plain sentence each | Text |

The nine screen tokens are `empty`, `loading`, `error`, `forbidden`, `not-found`, `first-use`, `no-results`, `submitting`, and `refused`, and `ready` names the drawn state with data, so `meta.states` holds those ten tokens. `PageFrame` alone also draws `signedOut` and `noBusiness`, the guard states for a signed-out reader and a reader with no business selected, which no screen record names and which `?litespec-state=` never forces, because they come from the session and tenancy. A page template forwards `signedOut` and `noBusiness` to `PageFrame` unchanged, `error` as `error`, `forbidden` and `not-found` as `forbidden`, and every other screen state it draws as `ready`, while the template itself draws the remaining states and marks its root with the screen token.

A helper module carries `whenToUse` and `whenNotToUse` beside its provenance, because it draws nothing. The `DataTable` contract says it owns its chrome, serves the `results` region of the `list`, `report`, and `workbench` archetypes, and is not for a few facts about one record.

### How a Copied UI Registry Item Upgrades

`litespec ui registry add <name>` copies the named item and every UI Registry item it depends on into the consumer tree, and `litespec ui registry upgrade [<name>]` updates copied files to the copies this release carries: with no name it upgrades every item the lock file records. Both commands record each file they write in `.litespec/ui-registry.lock.yaml` with the SHA-256 hash (`sha256:` followed by the lowercase hex digest) of this release's copy, so the lock file holds the base each copied file started from:

```yaml
schemaVersion: 1
litespecVersion: 7.0.0
items:
  litespec-list-page:
    files:
      src/lib/components/blocks/ListPage.svelte: sha256:<64-hex>
```

`upgrade` overwrites a file only when its on-disk hash equals the recorded base hash, adds a recorded file that is missing, records the new hash when a file already equals this release's copy, and leaves a file with local edits unchanged: it lists the file as locally modified and prints the `litespec ui registry diff` command that compares it with this release for manual merging. `add` likewise skips a pre-existing locally modified dependency file instead of stopping the install, lists every skipped file, and overwrites it only with `--force`. A lock file that cannot be read or written fails the command with exit code 1.

### How UI Registry Items Adapt to Their Container

Every reusable UI Registry item puts `@container` on its outer wrapper and switches its layout from the container width, so the same item stacks in a narrow panel and spreads in a full page. An item switches a mobile single-column stack at `@md:` (448px) or `@lg:` (512px) and never at `@sm:` (384px), because a phone-width panel still needs the stacked form. The Claimwick expense table keeps its identifier, amount, and state columns visible in a narrow container and brings secondary columns back at `@md:` and `@lg:`, so the saved route markup does not change when the panel around it changes.

### How UI Registry Items Keep Overflow Inside Their Wrappers

An item that scrolls sideways pairs `overflow-x-auto` with `overflow-y-hidden`, so vertical overflow clips inside the item instead of leaking a scrollbar or a focus ring onto the page. The one exception is an intentional keyboard-focusable scroll container, which carries `role="region"` and `tabindex="0"` so a keyboard reader can reach it. Short toolbars and chip rows wrap with `flex-wrap` instead of scrolling, so grouped controls stay visible without a sideways scroll region.

### Which Control Names a Panel and Which Names a Toggle

A trigger that governs its own panel is a tab: the tabs list carries `variant="line"` and each trigger owns one `Tabs.Content` panel, as a tabbed queue does. A selection that only filters a list or switches one view has no panel, so it renders as toggle buttons with `aria-pressed` inside a `role="group"`, never as panel-less `role="tab"` elements. The Claimwick expense list filters through pressed toggle buttons, while a screen whose sections each fill a panel uses real tabs.

### How Progress Reports Completion

Determinate progress renders through the stock `Progress` primitive with a clamped value and an accessible label, so the bar and its announcement read the same number. A readiness checklist derives its percent from the completed and total counts it receives and clamps the result from 0 to 100. WizardStepper derives its percent from its step count and renders it through the same primitive. A share bar in BreakdownList shows each row's part of the whole, so it is a data bar and not progress, and it may draw its width inline.

### How Routes Meet the Frame and UI Registry Items

A route composes the shared frame with the named UI Registry items in hand-written markup bound to its generated screen contract, so the record stays the source of truth and the route stays plain code. Each state of the screen draws through the frame with one heading, and empty states never duplicate header actions. The Claimwick expense list renders `ListPage`, which composes PageFrame with DataTable and TableToolbar, and the route reads its contract for its route, offers, and permissions, so a renamed use case fails the build at the route.

### How Opt-In CRUD Screen Shells Compose Floorplans

When `screen-shells` is configured, `litespec sync` writes slot-composed Svelte 5 archetype shells (`ListScreenShell.generated.svelte`, `DetailScreenShell.generated.svelte`, `FormScreenShell.generated.svelte`, and `SettingsScreenShell.generated.svelte`) once per frontend inside `src/`. A shell file is emitted only when at least one page-placed screen of that frontend opts in with `shell: generated`; unused shells are omitted, and existing bespoke screens keep `shell: custom` by default.

Each shell wraps its floorplan (`ListPage`, `DetailPage`, `FormPage`, or `SettingsPage`), inherits the display states and `?litespec-state=` sweep hooks, gates rendering through `screen.canRender`, renders inline `Alert` problem feedback with `onRetry`, and opens shared `{#snippet}` slots (`notice`, `headerActions`, `tabs`, `dialogs`) beside archetype-specific props and snippets:

- `ListScreenShell`: `rows`, `total`, `rowKey`, `rowHref`, `columns`, `paging`, `sorting`, `appliedFilters`, `onFilter`, `facets`, `searchValue`, `onSearch`, `onClearFilters`, `exportable`, `compact`, `highlight`, plus snippets `cells`, `rowActions`, `bulkBar`, `summary`, `toolbarExtra`, `empty`, and `detailDrawer`.
- `DetailScreenShell`: `record`, `titleFact`, `statusFact`, `refusal`, `narrowView`, `detailHref`, plus snippets `status`, `summary`, `facts`, `main`, `aside`, `activity`, and `master`.
- `FormScreenShell`: `controller` (binding a `forms.generated.svelte.ts` controller), `values`, `errors`, `refusal`, `options`, `uploads`, `cancelTo`, `onCancel`, `onSubmit`, `width`, plus snippets `fields`, `beforeFields`, `afterFields`, `review`, `problem`, and `actions`.
- `SettingsScreenShell`: `sections`, `controllers`, `values`, `errors`, `refusals`, `layout` (`"rail" | "directory"`), `onSave`, `onChange`, `onDiscard`, plus snippets `sectionBody`, `sectionActions`, and `directoryGroups`.

Bespoke and non-CRUD screens (`workbench`, `report`, `wizard`, `home`, `outcome`, `auth`, `landing`, `custom`), multi-line editors, calendars, storefronts, offline scanners, and auth or onboarding flows stay `shell: custom` so generated shells never flatten domain interactions into generic layouts. Setting `shell: generated` on a non-CRUD archetype, non-`page` placement (`modal`, `sheet`, `tab`, or `wizard-step`), or a screen missing required list, detail, form, or settings template facts records a sync error without silent fallback.

### Which Lint Rules Guard the Boundary

The plugin lives at `apps/eslint-plugin/`, versioned with the manifest release, and exports a `recommended` flat config for Svelte frontends. A consumer enables the set with one spread and carries no hand-written page rules of its own.

```js
import litespec from "@litespec/eslint-plugin";
export default [...litespec.configs.recommended];
```

| Rule | Fails on | Scope |
|:---|:---|:---|
| `@litespec/no-raw-color` | A raw color literal outside the application stylesheet | `src/**/*.{svelte,ts}` except `app.css` |
| `@litespec/route-imports` | A route import outside the boundary the provision below states and outside every `allow` entry, where an `allow` entry is an exact path or a wildcard prefix ending in `/*` or `*`; `@sveltejs/kit` is allowed, a dynamic `import()` with a static source is checked the same way, and `#lib/app/api/` is refused in page files | `src/routes/**` |
| `@litespec/no-non-const-assertions` | An `as` assertion other than `as const` | `src/routes/**`, `src/lib/modules/**`, and `src/lib/components/product/**`, except `*.generated.ts` and `src/lib/app/api/**` |
| `@litespec/no-style-element` | A `<style>` element in route, UI Registry item, or product component code | `src/routes/**`, `src/lib/components/blocks/**`, and `src/lib/components/product/**/*.svelte` |
| `@litespec/no-unpaired-overflow-x` | `overflow-x-auto` or `overflow-x-scroll` without `overflow-y-hidden` on the same element and without `role="region"` with `tabindex="0"` | `src/lib/components/blocks/**` and `src/lib/components/product/**/*.svelte` |
| `@litespec/no-sm-container-in-blocks` | An `@sm:` container variant in a UI Registry item or product component | `src/lib/components/blocks/**` and `src/lib/components/product/**/*.svelte` |
| `@litespec/no-iso-date-constructor` | A `new Date("YYYY-MM-DD")` literal call, which parses as UTC midnight and shifts the calendar day by timezone | `src/**/*.{svelte,ts}` |
| `@litespec/block-imports` | A UI Registry item importing `#lib/modules/*` or `src/routes/*` | `src/lib/components/blocks/**` |
| `@litespec/logical-direction` | A physical direction class, such as `pl-4` or `text-left`, where a logical class exists, such as `ps-4` or `text-start` | `src/lib/components/blocks/**`, `src/lib/components/product/**/*.svelte`, and `registry/blocks/**` |
| `@litespec/route-layout-vocabulary` | A spacing, sizing, typography, color, border, radius, or shadow utility, an arbitrary value, or an inline style in route markup under `src/routes/**/*.svelte` only | `src/routes/**/*.svelte` |
| `@litespec/no-block-outer-margin` | An outer margin, `mx-auto`, or a fixed width on the root of a UI Registry item | `src/lib/components/blocks/**` and `registry/blocks/**` |
| `@litespec/block-chrome` | A frame on the root of an item whose usage contract says it owns no chrome | `src/lib/components/blocks/**` and `registry/blocks/**` |
| `@litespec/route-template` | A route that does not render the template its screen's contract names in `template`, or a `+page.svelte` with no `litespec` screen mark or no contract entry for its screen when a generated screen contract file exists | `src/routes/**/+page.svelte` |
| `@litespec/no-raw-fetch` | A call to the global `fetch` outside transport glue, so reads and writes go through the generated client | `src/**/*.svelte`, `src/**/*.ts`, except `src/lib/app/api/**` and `**/*.gen.ts` |
| `@litespec/no-manual-query-keys` | A hand-written query key array in a route, screen, or module file, where keys come from the generated query options | `src/routes/**`, `src/lib/screens/**`, `src/lib/modules/**`, except `**/*.generated.ts` |
| `@litespec/no-legacy-svelte-stores` | An import from `svelte/store` or `$app/stores`, where state lives in runes and app state reads through `$app/state` | `src/**/*.svelte`, `src/**/*.ts` |
| `@litespec/no-state-sync-effect` | An `$effect` whose whole body assigns one value into a `$state` variable instead of deriving it with `$derived` | `src/**/*.svelte`, `src/**/*.svelte.ts` |
| `@litespec/module-entry-imports` | An import in a module or screen file that reaches into another module past its `index` entry point, or into another screen slice | `src/lib/modules/**`, `src/lib/screens/**` |
| `@litespec/use-shared-form-creator` | A `<form>` element in a route, screen, or module component whose file imports no shared form creator | `src/routes/**/*.svelte`, `src/lib/screens/**/*.svelte`, `src/lib/modules/**/*.svelte` |
| `@litespec/exhaustive-refusal-handling` | A switch on a refusal code, status, kind, state, or problem value with no `default` case, or an else-if chain on one refusal code with no final `else` | `src/routes/**`, `src/lib/screens/**`, `src/lib/modules/**` |
| `@litespec/route-permission-gate` | A route or screen component implementing a screen whose generated contract names permissions, while the file carries no permission gate | `src/routes/**/*.svelte`, `src/lib/screens/**/*.svelte`, `src/lib/modules/**/screens/**` |
| `@litespec/thin-route-script` | A data call, a `$state` declaration, or a function declaration in a `+page.svelte` instance script, where screen logic lives in the screen slice | `src/routes/**/+page.svelte` |

The table above names each of the twenty-two rules with what it fails on and the files it covers. The recommended config applies all twenty-two with strict file scoping so installed primitives under `ui/**` and generated files never false-positive; `route-template` takes no options because it reads the route's `litespec` mark and the `template` line of that screen in `screen-contracts.generated.ts`. Upstream primitives use arbitrary CSS variables and data attribute selectors, so no rule bans those forms and review reads them as upstream code.

### How a Page Template Draws a Page

A list, detail, form, or other page is drawn by one page template, and a route fills the template's inputs instead of drawing its regions. The page templates are `HomePage`, `ListPage`, `DetailPage`, `FormPage`, `WizardPage`, `SettingsPage`, `WorkbenchPage`, `ReportPage`, `AuthPage`, `OutcomePage`, and `LandingPage`.

The list template, `ListPage`, draws its regions in order: the header with the page's one command zone, the toolbar with the filters and the count, the results, the bulk bar when one is given, and the pager. A route passes the screen contract, the labels, the rows, and the state. The template reads the column kind to choose the cell: money is exact text in the pattern the entry point names, a moment is written in the entry point's moment pattern, and a status is a status badge toned by the route's labels.

A table states its moment zone once above the rows when every row shares one offset, and the Claimwick expense list shows `Times in UTC+01:00` over its submission column.

The template draws the state token it is given, and marks its root `data-state` with that token, so a reader and the route health sweep see the same state. A forced state in the address, `litespec-state=<token>`, takes the place of the given state in the browser, so the sweep reaches a state the data does not produce. A template honors only the states it draws: a forced state it does not draw is ignored. Each command in the header carries `data-command` with its use case id, and the one primary command is the filled button.

### How Page Templates Forward Guard States and Commands

Eight page templates draw through `PageFrame` and forward its guard states: `DetailPage`, `FormPage`, `HomePage`, `ListPage`, `ReportPage`, `SettingsPage`, `WizardPage`, and `WorkbenchPage` pass `signedOut` and `noBusiness` to the frame unchanged, take the guard title, description and action from the drawn state's label copy, and let a route override them through `guardTitle`, `guardDescription`, `guardActionHref`, and `guardActionLabel`, with the back link as the default action. The Claimwick expense list passes its signed-out copy and a sign-in address, so a signed-out reader sees the sign-in action instead of a back link to the list.

`PageFrame` counts the header commands of its actions region by their `data-command` markers, not by every button and link, so a control with no marker stays out of the count and a command drawn through a template counts by the marker it carries. Past its command cap of four, the frame writes a warning in development only and draws the page as given, so no production page fails to render over a header with too many commands. The Claimwick expense list draws its one primary command with `data-command="use-case/spending.submit-expense"`, which the count reads as one.

A form screen whose contract lists `forms` draws one submitted command at a time: `commandId` names the entry whose fields the page draws and whose id the submit carries as `data-command`, and without it the template draws the contract `form` or the first `forms` entry. A wizard step names its own submitted command the same way through the step's `commandId`, and the final wizard command carries the last step's command. In the library's place-a-hold wizard, the last step submits the hold command its `commandId` names among the contract forms.

`ListPage` pages by cursor when a route gives `onLoadMore` and `hasMore`: it draws one Show more control marked `data-command="load-more"` in the pager region while more rows can load, and no pager beside it. Its toolbar search binds through `searchValue` and reports each change through `onSearch`, unless the route draws its own `search` snippet in the toolbar region.

`WorkbenchPage` draws its modes as toggle buttons with `aria-pressed` in one group, from its `modes` prop or from the contract modes, and a workbench whose contract declares no facts draws no fact list. `AuthPage` draws a `providers` snippet above the credential form for provider buttons that carry their own `data-command`, and a `body` snippet replaces the credential form and its submit region while the brand, title, alerts, and footer stay drawn.

### How Table and Toolbar Items Show Counts and Pages

`DataTable` caps its scroll region through `maxHeight`, distinguishes an empty table with no data from one with no match through `emptyMode` and offers the clear-filters action through `onClearFilters` in the second case, prints the route's `countText` under the table, and draws a route `selectionBar` snippet with the selected ids and a clear action while rows are selected. The Claimwick expense list passes its `countText` for the shown rows and clears its filters from the no-match empty state.

The `TableToolbar` item ships its `FacetPopover`, `ActiveFilterChips`, and `PaginationBar` files with it. A facet popover searches by default past eight options and follows `searchable` when a route sets it. Applied chips collapse past `maxVisibleNarrow` chips at a narrow width, three by default. The pagination bar draws a page jump past twenty pages when `showPageJump` is set, and the toolbar draws a route `chips` snippet for the applied filters and badges its secondary filters control with `activeSecondaryCount`.

### How Inputs and Drawers Show Errors and Queues

`FileUpload` in queue mode presents the file list the route owns: the route passes `files` with each file's status, progress, and error, takes the chosen and dropped files through `onFilesSelected`, and draws remove and retry per file through `onRemoveFile` and `onRetryFile`, while the single-file field keeps its check, replace, and Undo behavior.

`DetailDrawer` steps a queue through `onPrevious` and `onNext` with the `positionLabel` between them, draws a `summary` strip under its header, and holds Escape and outside dismissal under `preventClose` while its close button still closes. `ReportTree` hides zero leaves through `hideZeroRows` and states a caller-computed imbalance through `imbalanceMessage`.

`DateInput` and `DateRangePicker` take a caller `error` over their own invalid and range labels, `Combobox` reports its typed query through `onSearchChange` for server search, and `MultiSelectCombobox` collapses its selected chips past `maxVisibleChips` into one overflow chip. `ReadinessChecklist` takes localized blocking, ready, and recommended state words, and `WizardStepper` takes localized completed, skipped, and upcoming state words, so a screen in another language states each step in that language.

## Standards

### Install Upstream Primitives Inline from the Registry

**ID:** `litespec/packs/svelte/ui-package#install-upstream-primitives-inline-from-the-registry`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A Svelte frontend MUST install upstream shadcn-svelte primitives verbatim under its own component tree with the registry command, at the version the manifest pins in `uiBaseline`, except for two named local edits: the `card-header` action grid track `minmax(0,1fr)` and the `chart-tooltip` return that stops before it reads a first series that does not exist.

**Rationale:** Verbatim output merges cleanly on each upstream release, while a wrapper multiplies upgrade cost and hides intent, so review tells drift from design only when local changes stay small. The `minmax(0,1fr)` track lets a long card action shrink inside the header grid instead of widening it, and the `chart-tooltip` return lets the primitive compile under `noUncheckedIndexedAccess`. The registry command's own substitutions (path aliases, icon imports and style classes) are not edits. The manifest records the named edit beside `uiBaseline`, and no tool reads that record.

**Example:** The Claimwick console installs sidebar, card, button, table, dialog, and sonner from the registry and composes them in hand-written routes, so an upstream release lands without reconciling a fork beyond the two named edits.

**Reviewed for:** Does each installed primitive match its registry source except for the two named edits, and does the tree hold no wrapper package between routes and the registry output? Check the component tree beside the manifest `uiBaseline`.

### Define the Theme Once in the Application Stylesheet

**ID:** `litespec/packs/svelte/ui-package#define-the-theme-once-in-the-application-stylesheet`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A Svelte frontend MUST define its light and dark OKLCH palette, its inline theme mapping, and its `--input` border token once in its application stylesheet beside mode-watcher, with the input border at 3:1 or more contrast against its background in both modes.

**Rationale:** One stylesheet gives the brand one home while primitives read its variables, so a second source cannot split the look and review finds every color in one file. WCAG 1.4.11 asks for 3:1 contrast on the visual boundary of a control, so an input without that border is hard to find.

**Example:** The Claimwick console defines its light and dark OKLCH values with one inline theme mapping in its application stylesheet, and every route reads the same values through the primitives, including the input border.

**Reviewed for:** Do all colors and theme values, including the input border token, come from the application stylesheet, and does that border reach 3:1 against its background in light and dark? Check the stylesheet and the route sources.

### Refuse Raw Colors Outside the Stylesheet

**ID:** `litespec/packs/svelte/ui-package#refuse-raw-colors-outside-the-stylesheet`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Route and component code MUST NOT name a raw color literal outside the application stylesheet.

**Rationale:** A literal in route or component code splits the brand into two sources, and each split hides which value the reader sees until someone compares files by hand.

**Example:** A Claimwick route takes its warning tone from the stylesheet variables through the badge variant instead of writing a literal beside the markup.

**Checked by:** `pnpm eslint` fails on any raw color literal outside the application stylesheet.

### Compose Each Route from the Frame and Named Blocks

**ID:** `litespec/packs/svelte/ui-package#compose-each-route-from-the-frame-and-named-blocks`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST render the one page template that its generated screen contract names, filled from that contract, or `PageFrame` with the layout primitives when the contract names `PageFrame`.

**Rationale:** The template draws the heading, the commands, the states and the layout of its archetype, so a route holds only the words, the data and the commands of its screen, and every screen of one archetype looks and behaves alike. The mapping from archetype to template lives in the contract, and typed contracts fail the build when an identifier or permission drifts, so the record stays the source of truth and the route stays plain code.

**Example:** The Claimwick expense list renders `ListPage` with its columns, filters, rows and commands and reads `screen-contracts.generated.ts` for its route, offers, permissions and template, so a renamed use case fails the build at the route and a route that renders `DetailPage` instead fails lint.

**Checked by:** `pnpm eslint` fails a route that renders another page template than the one its generated screen contract names, and fails a `+page.svelte` with no `litespec` screen mark or no contract entry for its screen when a generated screen contract file exists, through `@litespec/route-template`.

### Refuse Thin Wrappers Around Upstream Primitives

**ID:** `litespec/packs/svelte/ui-package#refuse-thin-wrappers-around-upstream-primitives`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A frontend MUST NOT add a UI Registry item that only renames a primitive without owning state or a cross-screen invariant.

**Rationale:** A rename adds an import hop with no behavior while each copy drifts from the primitive it shadows, so the tree fills with aliases that read as API while upstream fixes pass them by.

**Example:** The Claimwick console composes Alert, Card, and Sheet directly from installed primitives instead of adding aliases such as Callout or StatCard, and it reserves UI Registry items for stateful pieces such as ConfirmDialog and DataTable.

**Reviewed for:** Does every UI Registry item own state or a cross-screen invariant with no rename-only alias in the tree? Check the UI Registry item folder beside the installed primitives.

### Install Registry Blocks as Editable Source

**ID:** `litespec/packs/svelte/ui-package#install-registry-blocks-as-editable-source`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A team that reuses a LiteSpec UI Registry item MUST copy its source from the UI Registry into its own tree and own the copy after the copy lands, with `litespec ui registry add` and `litespec ui registry upgrade` recording the SHA-256 hash of this release's copy of each file they write in `.litespec/ui-registry.lock.yaml` and `upgrade` overwriting only a copied file whose on-disk hash still equals its recorded hash.

**Rationale:** Copied source stays editable beside the routes it serves while the UI Registry stays a starting point, so a team adapts an item without waiting on a package release and later improvements arrive as a fresh copy.

**Example:** The Claimwick console copies the page frame source from the UI Registry and adjusts its header copy in its own tree, so the shared starting point stays clean and the product keeps its own words.

**Reviewed for:** Does reused UI Registry item source live in the app tree as owned code with no package dependency on the UI Registry, with each written file recorded in `.litespec/ui-registry.lock.yaml`? Check the UI Registry item folder, the package manifest, and the lock file.

### Keep Route Imports Inside the Boundary

**ID:** `litespec/packs/svelte/ui-package#keep-route-imports-inside-the-boundary`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route file MUST import only installed primitives, owned UI Registry items, product components, module entry points, the query library, SvelteKit helpers including `@sveltejs/kit`, generated contracts and records and language files, and stylesheets, with app frame code allowed only in layout files that draw no screen and `#lib/app/api/` allowed in no page file.

**Rationale:** A route that reaches past its boundary couples its address to files that move with another module, so the next module edit breaks the route while entry points keep each public surface in one place the route reads.

**Example:** A Claimwick expense route imports its table and filter from owned UI Registry items, its query options from the spending entry point, its labels from the language dictionary, and its contract from the generated file, with nothing else crossing the boundary.

**Checked by:** `pnpm eslint` fails on any route import outside the stated boundary, including a dynamic `import()` with a static source, through `@litespec/route-imports`.

### Solve Layout with Stock Primitives Before Customizing

**ID:** `litespec/packs/svelte/ui-package#solve-layout-with-stock-primitives-before-customizing`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A Svelte frontend MUST solve layout, spacing, state styling, and visual defects through stock shadcn-svelte primitives, established upstream templates (such as `sidebar-07` and `dashboard-01`), and the Tailwind v4 stylesheet before customizing through Tailwind tokens, layout composition, or shared UI Registry blocks where a user job or UX reference requires it, keeping zero `<style>` blocks, zero raw colors, and zero thin wrappers around upstream primitives.

**Rationale:** Custom CSS and compensatory wrapper props fight upstream updates, hide missing Tailwind v4 variants or stock layout usage, and multiply drift across routes, so starting with stock defaults keeps every screen consistent and upgradeable. A user job or a UX reference that stock defaults cannot meet takes the change to Tailwind tokens, layout composition, or a shared UI Registry block in the same change instead of a weaker screen.

**Example:** When a Claimwick switch or tab renders without active styling or a toolbar dropdown stretches too wide, the developer checks the Tailwind v4 `@custom-variant` rules in `app.css` and composes stock primitives directly instead of adding a `<style>` block or a custom filter wrapper. When no stock composition meets a Claimwick user job, the developer upgrades the shared UI Registry block with Tailwind tokens and layout composition and keeps zero `<style>` blocks, zero raw colors, and zero thin wrappers.

**Reviewed for:** Did the change start with stock shadcn-svelte primitives, upstream layout templates, and `app.css` tokens, introduce custom CSS or wrapper props only where a user job or a UX reference required layout composition, Tailwind tokens, or a shared UI Registry block, and keep zero `<style>` blocks, zero raw colors, and zero thin wrappers? Check the route, UI Registry item, and stylesheet diff.

### Keep One Stable Shell Frame Width

**ID:** `litespec/packs/svelte/ui-package#keep-one-stable-shell-frame-width`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every in-shell route MUST render inside one consistent left-aligned container width under `Sidebar.Inset` with no page-container width jumps between list, detail, settings, and form routes, constraining standalone form line-length on the inner body or card instead of shrinking and centering the page container.

**Rationale:** Switching the outer page container between centered narrow and wide widths shifts the page heading horizontally on every navigation and tempts authors into custom layout hacks, while one stable shell frame keeps navigation calm and predictable.

**Example:** In the Claimwick console, every in-shell route shares one left-aligned `max-w-frame` frame (80 rem), and the standalone submit-expense form caps only its inner body at `max-w-form-body` (40 rem) while the page heading stays pinned to the same left edge as the expense list.

**Reviewed for:** Do all in-shell routes share one stable left-aligned container width and header alignment, with standalone forms capping only their inner body or card? Check `PageFrame` and the standalone form routes.

### Keep One Primary CTA per Screen View

**ID:** `litespec/packs/svelte/ui-package#one-primary-cta-per-screen-view`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A screen view MUST show at most one primary action outside dialog and row scopes, with every destructive confirmation using `variant="destructive"`.

**Rationale:** Two solid buttons in one view leave the reader to guess which command is the happy path, and a destructive button styled like the happy path reads as safe. One primary action names the next step, and destructive styling keeps danger visible.

**Example:** The Claimwick expense list keeps one primary New expense action in the page header. Its table shows Edit and Delete as two inline icon buttons, as `decide-row-actions-per-table` sets for two actions. Delete confirms through ConfirmDialog with `variant="destructive"`, because a deleted expense cannot be restored, so the red button reads as danger and not as save. A removal that can be restored offers Undo instead of a confirm.

**Reviewed for:** Does any screen view render more than one `variant="default"` button outside dialogs and row actions, a destructive confirmation without `variant="destructive"`, or a restorable removal that confirms instead of offering Undo? Check the route sources and the ConfirmDialog callers.

### Open Each Workbench in the Mode That Can Act on the Selected Row

**ID:** `litespec/packs/svelte/ui-package#smart-default-workbench-mode-and-honest-controls`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A workbench MUST open in the mode that can act on the selected row.

**Rationale:** A workbench that opens on an empty mode asks for an extra click on every row. Defaults that follow the row keep the frequent path short.

**Example:** The Claimwick reconciliation workbench reads the rule suggestion on the selected line and opens Record directly when no open item fits.

**Reviewed for:** Does any workbench open on a mode with no actionable target for the selected row? Check the workbench state modules.

### Hide Mode Controls When No Row Can Act

**ID:** `litespec/packs/svelte/ui-package#hide-mode-controls-when-no-row-can-act`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A workbench MUST hide its mode controls when no row can act on them.

**Rationale:** A mode control on empty data offers a choice that changes nothing, so the reader must find out that the control is empty by trying it.

**Example:** The Claimwick reconciliation workbench renders a full width Empty card, with no mode controls, when the open count is zero.

**Reviewed for:** Does any workbench leave its mode controls visible when its data holds no actionable row? Check the workbench route and its state module.

### Refuse a Control That Ignores Its Query

**ID:** `litespec/packs/svelte/ui-package#refuse-a-control-that-ignores-its-query`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** A workbench MUST NOT ship a search or assistant control whose result ignores its query.

**Rationale:** A search or chat control that ignores its input teaches the reader not to trust the product. Every shipped control answers its query or is removed.

**Example:** The Claimwick command palette filters the pages and actions it lists as the reader types.

**Reviewed for:** Does any search or assistant input in a workbench show results that ignore its query? Check the palette and companion components.

### Prioritize Table Columns and Outer Pagination

**ID:** `litespec/packs/svelte/ui-package#prioritize-table-columns-and-outer-pagination`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every DataTable MUST keep the primary identifier, the amount, and the state visible at 390px with secondary columns hidden.

**Rationale:** A reader on a narrow screen still needs the row name, its amount, and its state to act, so those columns are the last ones a table hides.

**Example:** The Claimwick expense table keeps Description, Amount, and Status visible at phone width, hides Category and Date until md, and declares Amount as a `money` column.

**Reviewed for:** Does any table hide its identifier, amount, or state at 390px? Check the table column definitions and the DataTable callers.

### Place Pagination Outside the Scroll Container

**ID:** `litespec/packs/svelte/ui-package#place-pagination-outside-the-scroll-container`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every DataTable MUST render its pagination as a sibling footer outside the scroll container.

**Rationale:** A pagination control inside the scroll container sits off screen on the first page, so the reader must scroll the table to find the next page.

**Example:** The Claimwick expense table renders Show more in a footer below the scroll container.

**Reviewed for:** Does any DataTable place its pagination or load-more control inside its scroll container? Check the DataTable callers and the footer slot.

### Keep Row Links Active on Custom First Cells

**ID:** `litespec/packs/svelte/ui-package#keep-row-links-active-on-custom-first-cells`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every DataTable MUST keep the row link active when a custom first-column cell replaces the default text.

**Rationale:** A custom first cell that drops the row link strands the row, because the reader has no link to open the record.

**Example:** In the Claimwick expense table, a first cell that renders a custom description still opens the expense when the row link is followed.

**Reviewed for:** Does a custom first cell in any DataTable drop the row link? Check the column definitions and the row link callers.

### Mark Destructive Single Row Actions

**ID:** `litespec/packs/svelte/ui-package#mark-destructive-single-row-actions`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every DataTable MUST render a single row action that removes data with the destructive variant.

**Rationale:** A destructive action styled like the happy path reads as safe, and a single action has no menu label to signal it.

**Example:** A Claimwick expense row whose only action is Delete renders it with `variant="destructive"`.

**Reviewed for:** Does a destructive single row action render with the default variant? Check the DataTable row action definitions.

### Give Every Column One Kind

**ID:** `litespec/packs/svelte/ui-package#give-every-column-one-kind`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every DataTable column MUST declare exactly one kind, `money`, `quantity`, `date`, `date-time`, `status`, `id`, or `text`, taken from the record's field type.

**Rationale:** The kind fixes alignment, numerals, truncation, sort, and totals, so a column cannot set its numeric behavior through a separate flag that disagrees with its data.

**Example:** The Claimwick expense table declares Amount as `kind: 'money'`, so it aligns its figures, sorts numerically, and sums exactly without a sort expression.

**Reviewed for:** Does each DataTable column declare one kind taken from the record field type? Check the column definitions beside the record's field types.

### Compute Money Totals Exactly

**ID:** `litespec/packs/svelte/ui-package#compute-money-totals-exactly`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every DataTable total MUST add money and quantity values as exact decimal text, never as a JavaScript float.

**Rationale:** A float sum drifts by fractions of a cent across rows, so the total can differ from the rows the reader can see.

**Example:** The Claimwick expense table's Amount total adds the decimal amounts of the rows it shows, so the total matches those rows exactly.

**Reviewed for:** Does any DataTable total add money as a JavaScript number? Check the functions passed to `summaryValue` and `groupSubtotal`.

### Set Row Height by Density

**ID:** `litespec/packs/svelte/ui-package#set-row-height-by-density`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every DataTable row MUST take its height from the density preset alone, whether or not its select or expand control shows.

**Rationale:** A row that grows when a control appears is taller than its neighbors, so the list scans unevenly.

**Example:** The Claimwick expense table keeps one row height in each density preset, whether or not a row's select control is shown.

**Reviewed for:** Does a DataTable row change height when a select or expand control appears? Check the row height classes by density in the DataTable source.

### Name Rows from Readable Text

**ID:** `litespec/packs/svelte/ui-package#name-rows-from-readable-text`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every DataTable MUST take the accessible name of each row's select control from the row's readable first-column text, never from an internal identifier.

**Rationale:** A screen reader that announces an identifier gives no way to tell rows apart, while the readable text names the record the reader is acting on.

**Example:** The Claimwick expense table names each row's checkbox by the expense description, not by its database identifier.

**Reviewed for:** Does a row select control take its name from an internal identifier? Check the `selectRowLabel` callers and the row label helper.

### Keep Contextual Help Out of Critical Work Paths

**ID:** `litespec/packs/svelte/ui-package#keep-contextual-help-out-of-critical-work-paths`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A workbench, dialog, or form MUST keep permanent help cards, bordered explainer boxes, and empty disclosure triggers out of the active work area, using a header popover help icon, a card description or field hint, or a single accordion, and rendering each disclosure trigger only when detail content exists.

**Rationale:** Help stacked in the work area pushes the task down the page and reads as content, while a disclosure trigger with no detail teaches the reader that help is empty. Help beside the heading or the field stays available without covering the task.

**Example:** The Claimwick expense record shows its rule explanation in one Accordion item in the header area, and the reconciliation workbench uses a Popover help icon in the decision card header. The rule explainer renders its ghost trigger only when formula lines, source, note, or children exist.

**Reviewed for:** Does any workbench, dialog, or form stack help cards or explainer boxes in its body, or render a disclosure trigger with no detail content? Check the workbench and explainer components.

### Switch Block Layout at Container Breakpoints

**ID:** `litespec/packs/svelte/ui-package#switch-block-layout-at-container-breakpoints`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A reusable UI Registry item MUST put `@container` on its outer wrapper and switch its mobile single-column stack at `@md:` or `@lg:`, never at `@sm:`.

**Rationale:** A UI Registry item copied into pages of different widths reads its own container, so the same markup stacks in a sidebar panel and spreads in a full page. Switching at `@sm:` unfolds the item at a phone-width panel where the stacked form is still the readable one, and viewport breakpoints cannot tell the two placements apart.

**Example:** The Claimwick expense table puts `@container` on its outer wrapper, keeps Description, Amount, and Status visible in a narrow container, and brings secondary columns back at `@md:` and `@lg:`.

**Checked by:** `pnpm eslint` fails on an `@sm:` container variant in a UI Registry item through `@litespec/no-sm-container-in-blocks`.

### Pair Horizontal Overflow with Hidden Vertical Overflow

**ID:** `litespec/packs/svelte/ui-package#pair-horizontal-overflow-with-hidden-vertical-overflow`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST NOT use `overflow-x-auto` without `overflow-y-hidden` unless the element is an intentional keyboard-focusable scroll container with `role="region"` and `tabindex="0"`, with short toolbars and chip rows wrapping instead of scrolling sideways.

**Rationale:** Unpaired horizontal scrolling lets vertical overflow, focus rings, and popovers leak onto the page around the item. A named focusable scroll region stays reachable by keyboard, and a wrapped toolbar keeps every control visible without a sideways scroll.

**Example:** The Claimwick expense table scroll container pairs its horizontal scrolling with hidden vertical overflow, and its filter chips wrap onto a second line instead of scrolling off the edge.

**Checked by:** `pnpm eslint` fails on `overflow-x-auto` without `overflow-y-hidden` on the same element and without `role="region"` with `tabindex="0"` in a UI Registry item through `@litespec/no-unpaired-overflow-x`.

### Show Progress Through the Progress Primitive

**ID:** `litespec/packs/svelte/ui-package#show-progress-through-the-progress-primitive`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST render determinate progress through the stock `Progress` primitive with its value clamped to its range and an accessible label, so no determinate progress is drawn with an inline width style.

**Rationale:** The primitive announces the same value it draws, so a reader who cannot see the bar hears the same completion figure. A hand-drawn width announces nothing, and an unclamped value can draw past the end of its track when the counts behind it change. A share bar is a data bar and not progress, so the rule does not reach it.

**Example:** The Claimwick expense readiness checklist renders its completion through the stock `Progress` primitive, deriving its percent from the completed and total counts it receives and clamping the result from 0 to 100.

**Reviewed for:** Does any UI Registry item draw determinate progress with an inline width style, an unclamped value, or no accessible label? Check the progress call sites in the UI Registry item folder, and leave out data bars such as the share bars of BreakdownList.

### Leave the Frame to the Template Region

**ID:** `litespec/packs/svelte/ui-package#leave-the-frame-to-the-template-region`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST draw its content without an outer frame and leave the frame to its template region, unless it owns a scroll container or an overlay, in which case it draws its own chrome.

**Rationale:** The template region knows the page width, the heading, and the states around the item, so a frame drawn inside the item doubles the border and the padding. A scroll container needs its own border, sticky header, and focus ring, and an overlay needs its own surface, so the item that owns one draws them.

**Example:** The Claimwick expense table draws the border, sticky header, and inset focus ring of its own scroll region, while the list page template draws the frame around the toolbar and the table.

**Checked by:** `pnpm eslint` fails on a frame on the root of a UI Registry item whose usage contract says `ownsChrome` is false (a border, a shadow, a ring, or a card background on a rounded root) through `@litespec/block-chrome`, scoped to `src/lib/components/blocks/**` and `registry/blocks/**`.

### Fill the Container Without Margin or Fixed Width

**ID:** `litespec/packs/svelte/ui-package#fill-the-container-without-margin-or-fixed-width`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST fill its container through a `@container` root that sets no outer margin and no fixed width, and it uses logical direction classes.

**Rationale:** A fixed width or an outer margin keeps the item from following the container it sits in, so the same item cannot fill a phone panel and a full page.

**Example:** The Claimwick expense table's root is an `@container` element that takes the full width of the list template's region.

**Checked by:** `pnpm eslint` fails on an outer margin, `mx-auto`, or a fixed width on the root of a UI Registry item through `@litespec/no-block-outer-margin`, scoped to `src/lib/components/blocks/**` and `registry/blocks/**`.

### Keep Layout Choices Out of Item Options

**ID:** `litespec/packs/svelte/ui-package#keep-layout-choices-out-of-item-options`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST NOT offer an option that chooses its anatomy, width, column count, or layout.

**Rationale:** An item option that picks a layout lets each route draw a different page from the same data. An option that carries data or a state, such as a status, a count, or the loading state, is allowed, because the route supplies the content and the item draws it.

**Example:** PageFrame has no width option, so the Claimwick expense list cannot narrow its own frame, while its `state` option carries the loading, empty, and error states.

**Reviewed for:** Does any item prop choose the anatomy, width, or column count of its output? Check each prop in the item's props type beside its demo.

### Use Logical Direction Classes

**ID:** `litespec/packs/svelte/ui-package#use-logical-direction-classes`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A UI Registry item MUST use logical direction classes, such as `ps-4` and `text-start`, in place of physical ones, such as `pl-4` and `text-left`.

**Rationale:** A logical class follows the text direction, so the start and end sides stay correct when the text direction changes, while a physical class stays fixed to the left or right edge.

**Example:** The Claimwick expense table's Amount column aligns its figures with `text-end`.

**Checked by:** `pnpm --dir apps/registry lint` fails on a physical direction class in a UI Registry item through `@litespec/logical-direction`.

### Compose Regions from the Layout Primitives

**ID:** `litespec/packs/svelte/ui-package#compose-regions-from-the-layout-primitives`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A route or template MUST arrange the content of a region with Stack, Cluster, Grid, Split, and Section, draw each gap from a spacing role, and leave every child without its own outer margin or fixed width.

**Rationale:** When each author sets gaps and widths by hand, two pages built from the same items drift apart by a few pixels and no check can say which one is wrong. The primitives take a closed set of props, so the rhythm of a page is the same wherever the page is built.

**Example:** The Claimwick expense list stacks its toolbar and table in a Stack at the `section` gap, and the route passes no gap, margin, or width class.

**Reviewed for:** Does a region set its own gap, margin, padding, or width instead of using a primitive? Check each template region and each `custom` route.

### Keep Route Markup to the Layout Vocabulary

**ID:** `litespec/packs/svelte/ui-package#keep-route-markup-to-the-layout-vocabulary`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A route MUST NOT set a spacing, sizing, typography, color, border, radius, or shadow utility, an arbitrary value, or an inline style on its markup.

**Rationale:** Those choices belong to the template regions, the layout primitives, and the items, which draw them the same way on every page. A route that sets them redraws the page, and the next route draws it differently. Arrangement classes such as `flex`, `grid`, and `items-center` stay open, because they choose no size.

**Example:** The Claimwick expense list route renders the list template and passes its columns and rows, so its markup carries no `mt-4`, `gap-3`, or `text-lg`.

**Checked by:** `pnpm lint` reports `@litespec/route-layout-vocabulary` for each such class token or inline style in `src/routes/**/*.svelte`, with the class token, its category, and the template region or primitive that draws it.

### Carry the Token Block in the Application Stylesheet

**ID:** `litespec/packs/svelte/ui-package#carry-the-token-block-in-the-application-stylesheet`

**Strength:** required

**Applies to:** artifact: component

**Statement:** The application stylesheet MUST carry the token block of the starter between the markers `litespec-tokens:start` and `litespec-tokens:end`, with its spacing roles, type roles, content widths, and touch rule unchanged.

**Rationale:** The roles and the touch rule give every product the same rhythm and the same target sizes, and a product that edits them separates its pages from every item that reads them. Brand colors, radii, and the font sit beside the block, so a product keeps its look.

**Example:** The Claimwick console stylesheet holds the starter's block untouched and sets its own palette and font above it.

**Checked by:** `litespec-maintain validate` reports `SCHEMA_INVALID` when the starter stylesheet or the UI Registry Preview stylesheet holds no token block, or when the two blocks differ.

### Reach 44 Pixels at Phone Width Through the Touch Rule

**ID:** `litespec/packs/svelte/ui-package#reach-44-pixels-at-phone-width-through-the-touch-rule`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Every interactive control MUST reach 44 px of height at a viewport narrower than 40 rem through the touch rule of the token block, and a checkbox, radio, or switch takes its 44 px target from its label.

**Rationale:** A fingertip covers about 9 mm, and a smaller target is mis-tapped often enough to make a form feel broken. One rule in the base layer sets the size for the buttons, tabs, comboboxes, menu items, and inputs of every item and route, so no item repeats it and no route lowers it.

**Example:** The `DataTable` row checkboxes in the Claimwick expense list sit in a 44 px label target at 390 px, and its filter buttons reach 44 px without a class on the route.

**Checked by:** `litespec ui audit` reports `target-too-small` for an interactive element under 24 px, or under 44 px below 40 rem, and `pnpm --dir apps/registry test:stress` measures every UI Registry item at 390 px.

### Keep Visible Text at 12 Pixels or Larger

**ID:** `litespec/packs/svelte/ui-package#keep-visible-text-at-12-pixels-or-larger`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** Visible text MUST be at least 12 px, drawn through the type roles `page-title`, `section-title`, `body`, `meta`, and `badge`.

**Rationale:** Text under 12 px is hard to read on a phone and fails more readers than any other single choice, and a closed set of roles keeps each size tied to its job. The smallest role, `badge`, is 12 px.

**Example:** The Claimwick expense table sets its figures and labels in `body` at 14 px and its column hints in `meta` at 13 px.

**Checked by:** `litespec ui audit` reports `text-too-small` for visible text under 12 px, skipping text only a screen reader reads.

### Declare the Usage Contract of Each UI Registry Item

**ID:** `litespec/packs/svelte/ui-package#declare-the-usage-contract-of-each-ui-registry-item`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each UI Registry item MUST carry the usage contract fields in its `registry.json` `meta`, taking every value from the closed vocabulary the usage table states, and each helper module carries `whenToUse` and `whenNotToUse`.

**Rationale:** A template and an agent choose an item from its contract, so a field left out or a value outside the vocabulary makes the choice a guess. A closed vocabulary lets a tool list the items for a region or an archetype and lets the lint rules read whether an item owns chrome.

**Example:** The `litespec-data-table` entry names the region `results`, sets `ownsChrome` to true because the table owns its scroll container, and lists the `list`, `report`, and `workbench` archetypes.

**Checked by:** `litespec-maintain validate` reports `SCHEMA_INVALID` for each UI Registry item with a missing or blank field, a value outside its vocabulary, an undated source, or a departure without `what`, `why`, and `evidence`, scoped to `registry/registry.json`.

### Keep Core UI Registry Items Free of Extension Dependencies

**ID:** `litespec/packs/svelte/ui-package#keep-core-ui-registry-items-free-of-extension-dependencies`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A core UI Registry item MUST NOT depend on an item an extension owns, and an extension item depends only on core items and items of its own extension.

**Rationale:** A project that does not select an extension never receives its items, so a core item that imports one would install broken, and an item that imports another extension's item would install under the wrong switch.

**Example:** A door-work extension's check-in panel may import `litespec-stack` and its own sync status item. `litespec-list-page` may not import the check-in panel, because a project without the extension would receive a list page that fails to build.

**Checked by:** `litespec-maintain validate` reports `REGISTRY_EXTENSION_DEPENDENCY` for a core item or a foreign extension item in the dependencies of an item, scoped to `registry/registry.json`.

### Name One Default Page Template for Each Archetype

**ID:** `litespec/packs/svelte/ui-package#name-one-default-page-template-for-each-archetype`

**Strength:** required

**Applies to:** artifact: component

**Statement:** The UI Registry MUST name the default page template of each of the twelve screen archetypes in the `defaultTemplateFor` field of the `meta` of exactly one `registry:block` item.

**Rationale:** `litespec sync`, `litespec scaffold`, the task packet and the route template rule each need the same answer to which template draws a screen. One field on the item holds it, so no tool keeps a copy that can drift, and an archetype with no template or with two leaves every tool to guess.

**Example:** `litespec-list-page` carries `defaultTemplateFor: "list"` and `litespec-page-frame` carries `defaultTemplateFor: "custom"`, so `litespec sync` writes `template: "ListPage"` for the Claimwick expense list and `template: "PageFrame"` for a `custom` screen, reading both from the registry.

**Checked by:** `litespec-maintain validate` reports `SCHEMA_INVALID` for an archetype that no item names or that more than one item names, for a value outside the twelve archetypes, and for an item that names an archetype its own `archetypes` list leaves out, scoped to `registry/registry.json`.

### Scaffold the Mapped Page Template Filled from the Record

**ID:** `litespec/packs/svelte/ui-package#scaffold-the-mapped-page-template-filled-from-the-record`

**Strength:** required

**Applies to:** artifact: route

**Statement:** `litespec scaffold screen/<id>` MUST write a route that renders the page template named in the screen's contract, filled from that contract and the records it names, with no placeholder text and no sample data.

**Rationale:** A scaffold that writes an empty frame leaves each author to compose the page from parts, which is where layout drift starts. A scaffold that writes the template leaves only the data to fill. When a record cannot fill the template, such as a list whose query returns no row identity, the scaffold writes nothing and names the missing record fact, so the gap is fixed in the record and not hidden in the route.

**Example:** Scaffolding `screen/claimwick-app.expense-list` writes `ListPage` with the six columns of the contract, the Submit Expense command, and `const rows: ListRow[] = [];` beside a comment naming `use-case/spending.list-expenses` as the query to read.

**Reviewed for:** Scaffold each screen of Claimwick and of the library product in a copy, checking that each route renders the template its contract names, holds no placeholder paragraph, and passes `svelte-check`.

### Pass the Page Contracts on Every Page Template

**ID:** `litespec/packs/svelte/ui-package#pass-the-page-contracts-on-every-page-template`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every page template MUST pass the page contracts of the UI Registry Preview in each state, at 390 and 1280 px, in the light and dark themes: one visible `h1` inside the one `main` landmark, a skip link that is the first Tab stop and moves focus into `main`, a name on each repeated landmark, and a Tab order that follows the document with no stop hidden or covered.

**Rationale:** A keyboard or screen reader user meets the page as a sequence, so a second `h1`, a missing skip target, an unnamed landmark or a Tab stop behind another element breaks the page for them while every screenshot looks right. A page that opens with an error summary moves focus to it so the refusal is heard first, and the skip link stays reachable backwards from the summary.

**Example:** The Claimwick sign-in page in its refused state opens with focus on the error summary, and Shift+Tab reaches the skip link, which Enter then moves into `main`; the same page in its ready state reaches the skip link on the first Tab.

**Checked by:** `pnpm --dir apps/registry test:pages` fails for a gallery page, state, width or theme that breaks a contract, over every page of the Pages gallery.

### Mark Each Region and Primitive with Its Data Region

**ID:** `litespec/packs/svelte/ui-package#mark-each-region-and-primitive-with-its-data-region`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each template region and each layout primitive MUST carry a `data-region` attribute that names it.

**Rationale:** The route health checks measure the rendered page by region, such as the left edge of the first region and the gaps between regions, and an unmarked region is invisible to them. A name on the element lets a check tell a page region from a stock part inside an item.

**Example:** Stack renders `data-region="stack"`, Section renders `data-region="section"`, and the Claimwick list template marks its toolbar and results regions.

**Reviewed for:** Does each template region and each primitive carry a `data-region` value that names it? Check the root element of each primitive in `registry/blocks` and each region of each template.

### Draw the State a Template Is Given and Mark It

**ID:** `litespec/packs/svelte/ui-package#draw-the-state-a-template-is-given-and-mark-it`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A page template MUST draw the display state token it is given, mark its root with `data-state` holding that token (`ready` when it draws data) on an element with no `data-slot`, and draw the state named by `litespec-state` in the address when it is one of the states the template draws.

**Rationale:** The route health sweep reaches a declared state by visiting the route with `litespec-state=<token>`, and it reads `data-state` to see which state the page drew. A template that ignores the address makes `state-missing` fail for every screen that uses it, and a template that marks a different value than it draws makes the marker lie.

**Example:** The Claimwick expense list declares `first-use`, `no-results`, `loading`, and `error`. `ListPage` marks its root `data-state="first-use"` and draws no toolbar when the address carries `litespec-state=first-use`.

**Checked by:** `litespec ui audit` reports `state-missing` for each state a screen record declares that the page does not draw when visited with `litespec-state`, and a note when the page marks no state.

### Render Each Offered Command with Its Use Case Marker

**ID:** `litespec/packs/svelte/ui-package#render-each-offered-command-with-its-use-case-marker`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A page template MUST render each command it is given as one control in the one command zone of the template, carrying `data-command` with the use case identifier.

**Rationale:** The route health sweep checks that every command a screen record offers has a visible control, and an identifier on the control is what ties the control to the record. One zone keeps the page from offering the same job in two places, and the single-primary rule has its own standard.

**Example:** `ListPage` draws "New expense" in its header with `data-command="use-case/spending.submit-expense"`, and draws no other control for that use case.

**Checked by:** `litespec ui audit` reports `command-missing` for an offered command with no visible control marked with its use case, and `command-zone` for commands in more than one region.

### Write Money and Moments Through the Value Format Helper

**ID:** `litespec/packs/svelte/ui-package#write-money-and-moments-through-the-value-format-helper`

**Strength:** required

**Applies to:** artifact: component, route

**Statement:** A cell or text that shows money or a moment MUST be written by `formatMoney` or `formatMoment` of `value-format` with the pattern option the entry point names in `entryPointFormats`, which keeps money as exact decimal text from the record to the cell.

**Rationale:** The entry point chooses one writing of an amount and one of a moment so that every screen reads the same, and a float or a hand-built string drifts from it. Exact decimal text keeps a sum of amounts equal to the amounts that make it.

**Example:** Claimwick's expense list writes `84.20` in USD as `USD 84.20` and a Tokyo-zone submission once in the table header, and its amount never passes through a JavaScript number.

**Reviewed for:** Does each money or moment value reach the screen through `value-format` with the entry point's pattern, with no number conversion of an amount?

### Move Focus to an Error Summary That Links Each Field Error

**ID:** `litespec/packs/svelte/ui-package#move-focus-to-an-error-summary-that-links-each-field-error`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A form template MUST show the errors of a refused submit in one summary that takes focus when it appears and links each error to the field it names.

**Rationale:** A person who submits with the keyboard or a screen reader cannot see which field failed unless the page tells them where to look. One summary that takes focus announces the problem once, and a link per error moves focus to the field to fix.

**Example:** In Claimwick's new expense form, submitting an amount above the receipt threshold with no receipt moves focus to the summary "There is a problem with this expense", and its link focuses the Receipt field.

**Reviewed for:** Does the form show one error summary that takes focus after a refused submit, with one link per error that focuses its field? Open the template's error state and press the link.

### Ask Before a Changed Form Is Left

**ID:** `litespec/packs/svelte/ui-package#ask-before-a-changed-form-is-left`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A form template MUST ask the person to stay or leave before it discards a changed draft, and asks nothing when the draft is unchanged.

**Rationale:** A draft lost to a mistaken click costs the person the whole entry, and a question on an untouched form is noise. The question names what is lost and keeps Stay as the default.

**Example:** In Claimwick's new expense form, typing a description and following the Back link opens a question that says the changes are lost, with Stay as the default. Following Back before typing leaves at once.

**Reviewed for:** Does the form open a stay-or-leave question only after a field changed, and does a saved draft stop asking? Change a field, then leave through the back link and the browser's own navigation.

### Keep a Draft, a Save and a Refusal for Each Settings Section

**ID:** `litespec/packs/svelte/ui-package#keep-a-draft-a-save-and-a-refusal-for-each-settings-section`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A settings template MUST keep a separate draft, Save command and refusal for each section, so that saving or refusing one section never changes another section's fields.

**Rationale:** A settings page holds unrelated rules, and a person who changes one expects only that rule to change. A shared draft makes a refusal in one section discard or block the others.

**Example:** In Claimwick's settings page, changing the receipt threshold and pressing Save threshold saves that section. A refusal of the threshold shows its sentence beside the amount and leaves the Approval reminders section as it was.

**Reviewed for:** Does each section own its draft, error list and save state? Change two sections, save one, and check that the other keeps its unsaved draft.

### Show the Answers with a Change Link Before the Final Wizard Command

**ID:** `litespec/packs/svelte/ui-package#show-the-answers-with-a-change-link-before-the-final-wizard-command`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A wizard template MUST show the person's answers with a link back to each step before its final command.

**Rationale:** The final command commits every step at once, so the person needs one place to see what they are about to commit and a way back to fix it without losing the other answers.

**Example:** In the library's place-a-hold wizard, the last step lists the chosen copy and the pickup branch, each with a Change link that returns to its step with the other answers kept.

**Reviewed for:** Does the last step list every answer with a change link, and does following a link keep the other answers? Complete the wizard and use each link.

### Draw Exact Totals for the Summable Columns of a Report

**ID:** `litespec/packs/svelte/ui-package#draw-exact-totals-for-the-summable-columns-of-a-report`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A report template MUST draw a totals row whose figure for each money or quantity column is the exact decimal sum of that column's rows.

**Rationale:** A report is read for its totals, and a float sum that drifts by a cent loses the reader's trust in every other figure. Summing decimal text keeps the total equal to what the rows show.

**Example:** The Claimwick reimbursed-expenses report lists 970.60 in USD at the foot of its amount column, the exact sum of its rows.

**Checked by:** The unit tests of `value-format` and `table-helpers` sum decimal text for every currency in their cases, and the stress suite compares the drawn totals row with the sum of the rows of `litespec-report-page`.

### Verify Every Registry Block and Its Configurable Options

**ID:** `litespec/packs/svelte/ui-package#verify-every-registry-block-and-its-configurable-options`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every addition or change to a UI Registry item in the UI Registry MUST ship complete with minimal stock-first consumer configuration, UI Registry Preview demos exercising every supported variant, density, slot, and edge state, unit tests for pure logic, automated browser stress and accessibility checks across narrow and desktop viewports in light and dark themes, and visual review of the rendered output.

**Rationale:** Consumers copy UI Registry items into their own apps and adapt them through their exposed variants, densities, slots, controlled state, and localized labels. Those consumer adjustment points are where layout overflow, clipping, contrast drift, and broken keyboard flows appear. Requiring every configurable option to be demonstrated, stress-tested, accessibility-checked, and visually inspected before shipping keeps the UI Registry reliable across unrelated products without untested props.

**Example:** Adding a density switcher and column visibility menu to `DataTable` ships with updated UI Registry Preview controls in `apps/registry`, boundary unit tests for the table helpers, Playwright stress and accessibility checks across narrow and desktop viewports in light and dark themes, synced starter copies, and visual review of screenshots before merging.

**Checked by:** `litespec-maintain validate` confirms every registered UI Registry item has a UI Registry Preview demo loader and matches its starter copy, and `apps/registry` runs `check`, `test:unit`, `build`, and `test:stress` across all registered items.

### Deliver Each UI Registry Item Complete

**ID:** `litespec/packs/svelte/ui-package#deliver-each-ui-registry-item-complete`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Every addition or change to a UI Registry item MUST land in one change with its source in `registry/blocks/`, its `registry/registry.json` entry with the usage contract and provenance `meta`, its mirrored copy in the starter, its row in the catalog table of this page, a UI Registry Preview demo, Vitest cases for its pure helpers, a passing stress and accessibility run, and a visual review of its screenshots.

**Rationale:** Each missing part fails in its own way: a missing starter copy ships an older block to a new app, a missing catalog row hides the item from a reader choosing one, and a missing demo leaves its options untested. Listing every part in one provision lets review catch a gap before merge.

**Example:** Adding a density control to `DataTable` updates `registry/blocks/DataTable.svelte`, its `registry.json` entry, the starter copy, the `litespec-data-table` row of the catalog table, a demo that shows each density, unit tests for the table helpers, and stress and screenshot checks in light and dark themes.

**Reviewed for:** Does the change contain every part the statement lists, and does the starter copy match the source? Diff `registry/blocks/` against the starter copy and open the item's Preview demo.

### Record the Pattern, Source and Departures of Each UI Registry Item

**ID:** `litespec/packs/svelte/ui-package#record-the-pattern-source-and-departures-of-each-ui-registry-item`

**Strength:** required

**Applies to:** artifact: component

**Statement:** Each UI Registry item MUST carry `pattern`, `source` and `departures` in its `registry.json` `meta`, where `source` names one primary source with the date it was read and `departures` lists each place the item differs from that source with what, why and the evidence.

**Rationale:** An item that copies a recognized pattern inherits what many products learned about it, and an item that departs silently loses that without anyone noticing. Naming the pattern, one primary source and each departure lets a reviewer judge the item against the norm instead of re-deriving the norm, and lets an agent that copies the item see where it bends. Settled by [decision/0137-render-pages-from-templates](../../intent/decisions/0137-render-pages-from-templates/0137-render-pages-from-templates.md).

**Example:** The `DataTable` entry in `registry/registry.json` names the pattern `data table`, cites the shadcn-svelte data table page with the date read, and lists the grouping and summary cells it adds as departures, each with the reason and the file that shows it.

**Reviewed for:** Does each item in `registry/registry.json` carry all three fields, with a dated source and a reason for every departure? Where no published norm exists, does `pattern` say so and mark the item a LiteSpec convention at `default` strength?

### Draw Only the Documents the Viewer Lists as Safe

**ID:** `litespec/packs/svelte/ui-package#draw-only-the-documents-the-viewer-lists-as-safe`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A document viewer MUST embed only a png, jpeg, gif or webp image, or an `application/pdf` document in an object, and only from an http, https, blob or data address; every other document draws a file card, and an address with another scheme draws the unavailable state.

**Rationale:** A stored document is data from outside the product. An SVG or an HTML file embedded in a page can carry script, and a `javascript:` address runs one when it is followed, so the viewer lists what it draws and shows the rest as a file the reader opens or downloads.

**Example:** Claimwick's expense record shows a receipt photo as an image and a scanned receipt as a PDF beside the facts, and draws a spreadsheet attachment as a file card with Open and Download.

**Reviewed for:** Does the item that draws a record's document pass its media type and address through `documentKindOf` and `isSafeDocumentUrl` of `document-viewer-helpers`, and does no route embed a document in an iframe or an unlisted type in an object? Check `DocumentViewer` and its unit tests.

### Keep a Typed Amount Exact and Refuse Extra Decimals

**ID:** `litespec/packs/svelte/ui-package#keep-a-typed-amount-exact-and-refuse-extra-decimals`

**Strength:** required

**Applies to:** artifact: component

**Statement:** An amount input MUST keep the typed amount as exact decimal text and refuse a value with more decimals than its currency has, without rounding it.

**Rationale:** Rounding a typed amount changes money without the person seeing it, and a number input or a float turns `0.1` and `0.2` into a sum that is not `0.3`. The refusal tells the person what the currency allows and leaves the amount they had.

**Example:** In Claimwick's expense form a person who types `12.345` in a euro field gets the message that euros take two decimals, and the field keeps `12.30`, the amount it held.

**Reviewed for:** Does each amount field keep the typed text exact, with no `type="number"` and no rounding, and refuse a value with one decimal too many? `MoneyInput` parses through `parseMoneyText` of `money-input-helpers` on blur and on Enter, and the money control of `FormFields` checks the amount with `isMoneyExact` when the form is validated. Type an amount with one decimal too many and check the message.

### Bind a Moment as an Instant with Its Offset

**ID:** `litespec/packs/svelte/ui-package#bind-a-moment-as-an-instant-with-its-offset`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A date-time input MUST bind an ISO 8601 instant with its offset, or null, and never a wall time without a zone.

**Rationale:** A wall time such as `09:30` pins down no moment until a zone says which clock it reads, so a backend that receives it guesses the zone. An instant with its offset names the same moment for every reader, and the zone select shows the person which clock they chose.

**Example:** In Claimwick a reminder set for 09:30 in Europe/Amsterdam binds `2026-12-14T09:30:00+01:00`, and a library event that starts at 09:00 in America/New_York binds `2026-01-15T09:00:00-05:00`.

**Reviewed for:** Does each date-time field bind an instant with its offset through `DateTimeInput`, with the zones the product lists, and send that text to the command? Type a time in two zones and compare the bound values.

### Refuse a Skipped Wall Time and Ask Which Instant a Repeated One Means

**ID:** `litespec/packs/svelte/ui-package#refuse-a-skipped-wall-time-and-ask-which-instant-a-repeated-one-means`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A date-time input MUST refuse a wall time that its zone skips, and ask which instant is meant when its zone repeats the wall time, and never choose for the person.

**Rationale:** On the day the clocks go forward a wall time does not exist, and on the day they go back one wall time happens twice. Moving a skipped time or picking one of two instants changes the moment the person asked for without telling them.

**Example:** In Claimwick, 02:30 in Europe/Amsterdam on 2026-03-29 is skipped, so the field leaves the bound value as it was and says to choose another time; 02:30 on 2026-10-25 happens twice, so the field offers the first and the second time with their offsets and binds only the one the person picks.

**Reviewed for:** Does a date-time field use `DateTimeInput`, so the skipped and repeated wall times of the product's zones are handled? Type the two times above and check that the first is refused and the second asks which one.

### Keep Non-CRUD and Bespoke Screens on Custom Composition

**ID:** `litespec/packs/svelte/ui-package#keep-non-crud-and-bespoke-screens-on-custom-composition`

**Strength:** required

**Applies to:** artifact: route, record:screen

**Statement:** A screen MUST stay on `shell: custom` when its archetype is outside `list`, `detail`, `form`, and `settings`, when its placement is not `page`, or when it implements a workbench, multi-line editor, report, wizard, calendar, storefront, offline scanner, or auth and onboarding flow, restricting `shell: generated` to standard page-placed CRUD screens with complete template facts.

**Rationale:** Generating generic shells for bespoke workflows forces multi-line editors, reconciliation matchers, wizards, calendars, and offline scanners into rigid CRUD chrome. Keeping `shell: custom` as the default and limiting `shell: generated` to `list`, `detail`, `form`, and `settings` pages with verified template facts gives CRUD screens slot-composed Svelte 5 consistency without flattening domain-rich screens.

**Example:** Claimwick's expense list sets `shell: generated` to compose `ListScreenShell.generated.svelte` with custom `cells` and `rowActions` snippets, while its flagged-expense review workbench, mileage wizard, and spending report keep `shell: custom`.

**Checked by:** `litespec model check` reports `sync-drift` (level S) when `shell: generated` is declared on a non-CRUD archetype, non-`page` placement, or a screen missing required template facts, and `pnpm eslint` reports `@litespec/route-template` when a route omits the component matching its contract `template` or non-null `shell`.

## Conventions

### Hide Chrome When Each Page Template Prints

**ID:** `litespec/packs/svelte/ui-package#hide-chrome-when-each-page-template-prints`

**Strength:** default

**Applies to:** artifact: component

**Default:** A page template drawn through `PageFrame` prints without its back link, header actions and retry control, with the frame width cap and the body shadows removed, the report template also hiding its parameters and exports, and the starter stylesheet hiding `aside`, `header`, the sidebar and any `.no-print` element.

**Replacement:** A consumer can replace this default with an explicit local convention that names what its printed pages hide.

**Rationale:** A reader holding a printed page cannot press a command or follow a back link, so those controls add noise on paper. The heading and the content stay, because they are what the reader prints.

**Example:** A printed Claimwick expense list keeps its rows and drops the Submit Expense command from its header.

**Reviewed for:** Does printing a page template from the browser hide its back link, header actions and retry control while the heading and content stay? Print a detail page and a report page, then compare each with its screen.

### Decide Row Actions per Table

**ID:** `litespec/packs/svelte/ui-package#decide-row-actions-per-table`

**Strength:** default

**Applies to:** artifact: component

**Default:** A DataTable shows its row actions inline as icon buttons when the table has up to two, as one labelled button when it has one, and in a trailing menu from three, with the count taken from the union of the actions across its rows.

**Replacement:** A consumer can replace this default with an explicit local convention.

**Rationale:** Inline icon buttons keep a short action set one tap away, and a menu from three keeps a busy row quiet. Deciding from the union of the rows means every row in a table shows the same control shape.

**Example:** The Claimwick expense table shows Edit and Delete as two inline icon buttons, because its rows have two actions.

**Reviewed for:** Does a DataTable choose its row action control from the union of its rows' actions? Check `rowActionMode` in the table helpers and the DataTable callers.

### Derive Each Form Control from the Field Type

**ID:** `litespec/packs/svelte/ui-package#derive-each-form-control-from-the-field-type`

**Strength:** default

**Applies to:** artifact: component, route

**Default:** A form draws each field with the control that its record type and option count select: a single choice of two to five options as a radio group, six to fifteen as a select, and more as a combobox; several values up to seven options as a checkbox group, and more as a multi-select combobox; a decimal or integer as a numeric input; a boolean as a checkbox; a reference to another record as a combobox; an amount as a money field with its currency; a file as an upload field; a list of objects as a line editor; and a date with a time as a date and time field that holds one instant.

**Replacement:** A consumer can replace this default with an explicit local convention that states other option counts.

**Rationale:** The record already states the type, so a route that picks its own control lets two forms in one product ask for the same value in two ways. The option counts are defaults that match no published source, so a product with long option labels can move them.

**Example:** Claimwick's submit expense form draws the description as a text input, the amount as a money field, and the receipt, a reference to a receipt record, as a combobox.

**Reviewed for:** Does each form field use the control that `controlOf` returns for its type and option count, with no route choice? Compare the form's controls with its command inputs.

### Draw a Section Save as Primary Only While Its Section Has Changes

**ID:** `litespec/packs/svelte/ui-package#draw-a-section-save-as-primary-only-while-its-section-has-changes`

**Strength:** default

**Applies to:** artifact: component

**Default:** A settings section draws its Save as the primary button while the section has unsaved changes, and as an outline button that is disabled while it has none.

**Replacement:** A consumer can replace this default with an explicit local convention.

**Rationale:** A page with several sections would show one primary button for each of them, so the page would offer many main actions. Drawing the primary button only where there is something to save keeps one main action per changed section, and usually one on the page.

**Example:** Claimwick's settings page opens with two outline Save buttons. After the threshold changes, only Save threshold turns primary.

**Reviewed for:** Does a section's Save change from outline to primary when its section changes? Check `SettingsPage` and the route health sweep's `primary-action-count` finding on the page.

### Show Each Fact Once with One Command Zone

**ID:** `litespec/packs/svelte/ui-package#show-each-fact-once-with-one-command-zone`

**Strength:** default

**Applies to:** artifact: component

**Default:** A UI Registry Preview demo states each fact once and holds one command zone.

**Replacement:** A consumer can replace this default with an explicit local convention.

**Rationale:** A demo that repeats a count in three places teaches the reader that the screen repeats it too, and two command zones leave the primary action unclear.

**Example:** The Claimwick home page shows its pending expenses once, in the attention chips, and its one command zone is the page header.

**Reviewed for:** Does each UI Registry Preview demo state each fact once and hold one command zone? Check the demo file under `apps/registry/src/lib/demos/`.

### Check a Chosen File Before It Uploads and Keep the Previous One on a Refusal

**ID:** `litespec/packs/svelte/ui-package#check-a-chosen-file-before-it-uploads-and-keep-the-previous-one-on-a-refusal`

**Strength:** default

**Applies to:** artifact: component

**Default:** A file field checks the chosen file's type and size against its limits before the upload starts, and keeps the file it already holds when it refuses the new one.

**Replacement:** A consumer can replace this default with an explicit local convention, such as a check by the document service after the upload.

**Rationale:** An upload that fails after a long transfer wastes the person's time, and a refusal that clears the field loses a file that was fine. The GOV.UK file upload page states the accepted types and size in the hint, and `FileUpload` follows it and adds the check, which that page does not describe.

**Example:** Claimwick's expense form states a PDF or an image of up to 5 MB, refuses a 12 MB photo before it uploads, and keeps the receipt that was already attached.

**Reviewed for:** Does the field run `validateFile` before any upload, show a refusal as the field's error, and keep the previous file? Choose a file of a refused type and one that is too large, and check both.

### Show a Record's Activity as Read-Only Entries in Time Order

**ID:** `litespec/packs/svelte/ui-package#show-a-records-activity-as-read-only-entries-in-time-order`

**Strength:** default

**Applies to:** artifact: component

**Default:** A record's activity draws as an ordered list of entries, newest first, each moment in a `time` element that carries its instant, with no control that edits or deletes an entry.

**Replacement:** A consumer can replace this default with an explicit local convention, such as oldest first for a log that the reader follows from the start.

**Rationale:** Activity is what happened, so an entry the reader can change stops being evidence. A `time` element gives assistive technology and the page's own scripts the instant without parsing the words around it.

**Example:** Claimwick's expense record lists Submitted, Returned for a missing receipt and Approved with their times, and offers no way to remove one.

**Reviewed for:** Does the activity use `Timeline`, with its entries in time order and no edit or delete control? Open the record and check the order and the time elements.

### Commit an Import Only When Its Review Lists No Row Error

**ID:** `litespec/packs/svelte/ui-package#commit-an-import-only-when-its-review-lists-no-row-error`

**Strength:** default

**Applies to:** artifact: route

**Default:** An import wizard refuses its commit until every required field has a column and the review lists no row error, says why beside the commit, and each error line names the row, the field and the reason.

**Replacement:** A consumer can replace this default with an explicit local convention that commits the valid rows and reports the rest, when the product's record states that partial import.

**Rationale:** `ImportMapper` holds the review while a required field has no column but counts and lists row errors without blocking, because some products accept a partial import. A product that does not accept one has to hold the commit itself, so a file with a bad row does not half-load.

**Example:** An expense import in Claimwick would map the Dutch headers, show three rows with a date that does not exist, and refuse Import expenses with the number of rows to fix until the file is corrected and read again.

**Reviewed for:** Does the commit of each import wizard wait on `onReadyChange` and on a review with zero row errors, and refuse with a reason otherwise, unless a local convention names a partial import? Load a file with one bad row and press the commit.

### Draw Part-to-Whole Quantities as Bars, Never as a Pie or Donut

**ID:** `litespec/packs/svelte/ui-package#draw-part-to-whole-quantities-as-bars-never-as-a-pie-or-donut`

**Strength:** default

**Applies to:** artifact: component, route

**Default:** A report or a home screen draws a share of a whole as horizontal bars with each value printed as text, a trend as a line, and a conversion through stages as a funnel, and draws no pie or donut chart.

**Replacement:** A consumer can replace this default with an explicit local convention for a chart that has two slices and a printed value on each.

**Rationale:** Readers compare lengths along a common baseline faster and more exactly than angles or areas, and a chart that shows its numbers as text needs no colour to be read. The Nielsen Norman Group advises avoiding pie and donut charts most of the time (`https://www.nngroup.com/articles/dashboards-preattentive/`, article dated 2017-06-18, read 2026-12-13).

**Example:** A Claimwick report of reimbursed totals draws the totals by category as bars with the euro amount at the end of each bar, the monthly totals as a time series, and the approval stages as a funnel.

**Reviewed for:** Does each chart on a report or home screen use `TimeSeriesChart`, `FunnelChart`, `Sparkline` or a bar chart from `ChartCard`, with its numbers available as text? Search the routes for a pie or donut series.
