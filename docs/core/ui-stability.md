# User Interface Stability

**Stack:** any

**Concern:** frontend-ui

People lose their place when the screen jumps between routes. This page is for anyone who builds a screen-based client. It states four outcome rules that hold the shell, the columns, and the content frame still while a person moves from screen to screen. The [craft contracts](ui-craft.md) state the surface and header anatomy these rules hold steady, and the [verification page](ui-verification.md) states the sensors that check the rendered result.

## Concepts

### The Persistent Shell and the Outer Column Frame

The persistent shell is the frame that survives navigation: the app navigation, the workspace switcher, and the page container that stay mounted while the route changes. Every floorplan inside the shell keeps one outer column frame, so the main column keeps its left edge and the page heading keeps its position from one screen to the next. Claimwick keeps its app navigation and workspace switcher mounted while the reader moves from the expense list to the expense form to settings, and the main column never shifts sideways.

### Floorplan Chrome and Reserved Content Slots

The floorplan chrome is the stable furniture of one screen: the page header, the tabs, the toolbar, and the outer frame that names the job. A reserved content slot is a sized region inside that chrome that stays mounted while its data arrives, holding its size with a geometry-matched skeleton instead of collapsing. Claimwick holds the approvals header, tabs, and toolbar on screen while the flag list arrives, and the table region keeps its size instead of dropping to a spinner.

### Header Variants and Layout Shift

A header variant names one header shape: the `(archetype, headerVariant)` pair that sibling screens share, with one height and one heading position. Layout shift is the visible movement of rendered content during or after navigation, measured per navigation against the project limit. Sibling screens that share a header variant render the same header height and heading position, so moving between them moves nothing above the content.

## Standards

### Keep the Shell and Column Geometry Across Screens

**ID:** `litespec/core/ui-stability#keep-the-shell-and-column-geometry-across-screens`

**Strength:** required

**Applies to:** artifact: route, component

**Statement:** The persistent shell MUST stay mounted across navigation, every in-shell floorplan MUST keep one outer column frame so the main column left edge and the page heading do not move, sibling headers of one `(archetype, headerVariant)` MUST share height and heading position within 2px, and the document scroll container MUST reserve a stable scrollbar gutter.

**Rationale:** A shell that remounts flashes the whole page, a second column frame moves the main column sideways, and headers that differ by a few pixels bounce the heading on every move. A gutter that appears late shifts the page at the moment of reading. One mounted shell, one column frame, matched sibling headers, and a reserved gutter keep every move still.

**Example:** Claimwick moves from the expense list to the expense form to settings with the shell mounted, one outer column frame, and the same header height and heading position within 2px, and its scroll container reserves the gutter before content arrives. The library moves from the patron catalogue to the loan form with the same still shell and column frame.

**Checked by:** `litespec ui audit` sensors `routeStability` and `headerGeometry`.

### Preserve Frame Stability During Navigation

**ID:** `litespec/core/ui-stability#preserve-frame-stability-during-navigation`

**Strength:** required

**Applies to:** artifact: route

**Statement:** Primary navigation MUST keep the floorplan chrome (page header, tabs, toolbar, outer frame) and the reserved content slots mounted while data arrives, MUST never collapse to a generic viewport spinner, MUST paint a recently visited screen from cache with no loading state, and MUST keep inline error recovery in place; total layout shift per navigation MUST stay at or below the project limit (default 0.02).

**Rationale:** Chrome that unmounts forces the reader to find the page again after every move, and a full-viewport spinner erases the context the reader was using. A cached screen that replays its placeholder wastes a visit the product already paid for, and an error that replaces the page hides the retry beside the work. Mounted chrome, cached repaint, and inline recovery keep the move and the failure in place.

**Example:** An approver opens Approvals and the header, tabs, and toolbar stay mounted while the flags arrive; returning to the expense list repaints from cache with no loading state, and a failed refresh keeps an inline retry card inside the reserved slot. The library holds the catalogue header and search toolbar in place while the loan list arrives.

**Checked by:** `litespec ui audit` sensors `routeStability` and `loadingFrameStability`.

## Conventions

### Animate Screen Changes with Native View Transitions

**ID:** `litespec/core/ui-stability#animate-screen-changes-with-native-view-transitions`

**Strength:** default

**Applies to:** artifact: route

**Default:** Animate a move between screens with the platform's native view transition where the browser offers one, keep persistent chrome and open overlays out of the animated group, skip a running transition when a second navigation starts, skip a change that only alters the query, and switch without animation when the reader asks for reduced motion.

**Replacement:** A product records a motion convention that names how screen changes animate, or that they switch without animation.

**Rationale:** A native transition tells the reader one screen replaced another without rebuilding the chrome, while animating the chrome itself moves the furniture the reader relies on. A second navigation that queues behind a running transition answers a stale request, and a transition on a query-only change delays data the reader already asked for.

**Example:** Claimwick cross-fades the expense list into the expense form with the native transition while the app navigation and the open receipt sheet stay out of the animated group, and a second rapid move cancels the running transition. Under reduced motion the same move switches with no animation.

**Reviewed for:** Does a move between screens animate only the main content, skip on a second rapid move, and stay still under reduced motion? Check a recording of five navigations, one with a dialog open.

### Self-Host Fonts with Metric Fallbacks

**ID:** `litespec/core/ui-stability#self-host-fonts-with-metric-fallbacks`

**Strength:** default

**Applies to:** artifact: component

**Default:** Serve web fonts from the product's own origin with a metric-matched fallback face, so no third-party font request runs and the heading does not move when the font arrives.

**Replacement:** A product records a font convention that names where its fonts come from and how the first paint matches them.

**Rationale:** A font fetched from outside the product arrives late and swaps the heading into new metrics, which moves the first line after the reader started it. A metric-matched fallback holds the same advance widths, so the swap changes the shapes without moving the lines.

**Example:** Claimwick serves its text face from its own origin with a metric-matched fallback, so the expense list heading keeps its position when the web font arrives. The library serves its catalogue heading the same way, with no outside font request on the page.

**Checked by:** `litespec ui audit` reports `route-shift-failed` when the heading moves across the font load or a page requests a font from another origin.

## Reference Example

This informative example demonstrates `litespec/core/ui-stability#keep-the-shell-and-column-geometry-across-screens` and `litespec/core/ui-stability#preserve-frame-stability-during-navigation`.

Claimwick moves from the expense list to the expense form to settings with the shell mounted and one outer column frame, so the main column and the heading never move. An approver opens Approvals with the header, tabs, and toolbar mounted, returns to a cached list with no loading state, and retries a failed refresh from the inline card inside its reserved slot.
