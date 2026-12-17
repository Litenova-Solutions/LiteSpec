# Public Surfaces

**Stack:** svelte

**Concern:** frontend-ui

Public Surfaces states the rules for pages a person reaches without signing in: a held reservation that counts down, a shell with no signed-in chrome, a printable ticket, and a tenant theme that must stay readable. It owns four UI Registry items for those pages, `litespec-hold-timer`, `litespec-public-shell`, `litespec-ticket-view` and `litespec-theme-contrast-helpers`, with the helper module `litespec-hold-timer-helpers` that the timer imports. A product whose pages all sit behind sign-in does not select it.

## Activation

Activation scope: `project`.

Applicable specification kinds: None.

You select `public-surfaces` when any of the following holds:

- A page that needs no sign-in holds something for a person for a limited time, such as a copy of a book held at a branch for a few minutes while the person finishes checking out.
- A page that needs no sign-in draws its own header and navigation instead of the signed-in application frame.
- A person prints or saves a ticket, receipt or confirmation of something the product confirmed.
- A tenant of the product sets its own brand colors and the product draws them.

## Baseline Relationship

This extension replaces no baseline provision. The UI Registry, its manifest fields and the rule that every route composes a page template stay under the [UI Package](../ui-package.md) page. A project that selects the extension installs its items with `litespec ui registry add`, which installs an extension item only for a project that names the extension in `selectedExtensions`. The items ship in no starter, and a core UI Registry item never imports one of them.

Selecting `public-surfaces` switches on no record type.

### The Hold Timer

A hold timer counts a time limit down for the person it limits. It states its phase in words beside the clock, speaks to a screen reader only at four moments, and offers an extend action only when the route supplies one. When the route supplies no `onExtend`, the timer draws no extend button and its non-extendable text states in words that the hold cannot be extended, so the person never waits for an action that no route offered. The route owns the hold: the item reports expiry and extension requests, and the route decides what each one does.

### The Public Shell

The public shell frames a page with no signed-in chrome: a skip link, header with brand and navigation, one main region, and a footer. It holds no hardcoded colors, so tenant theme variables flow by inheritance from the nearest ancestor. Setting `embedded` omits outer chrome for an iframe embed while keeping inherited theme tokens. Optional `banner`, `locale`, and `footer` snippets let the route supply top notices, locale controls, and legal links without shell-owned copy.

### The Ticket

The ticket view draws a confirmed thing as a printable page: its title, its status in words, its facts and its reference code as text. It draws a code graphic only while the ticket is valid.

### Tenant Colors

The theme contrast helpers compute the WCAG contrast ratio of a color pair and suggest a foreground that reaches the minimum, so a product can refuse a tenant theme before it saves it. The public shell adds no color of its own and inherits the tenant theme tokens from the nearest ancestor, on a standalone page and inside an embedded frame alike.

## Standards

### Show a Warning Before a Hold Expires

**ID:** `litespec/packs/svelte/ext/public-surfaces#show-a-warning-before-a-hold-expires`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A page that counts down a hold MUST show a warning before the hold expires and state in words when the hold can be extended and when it cannot.

**Rationale:** A time limit that expires without notice takes work away from a person who needs more time to finish, and WCAG 2.2 success criterion 2.2.1, Timing Adjustable, asks for a warning and a way to extend or turn off the limit. Stating the answer in words keeps a person from guessing whether pressing a button is worthwhile. An omitted `onExtend` gets the same plain answer in words, with no extend button drawn.

**Example:** A library copy is held at the Riverside branch until 10:00:45. In its last minute the page reads "Time is running out: 0:45" and offers "Extend the hold". When another member has the copy on reserve, the extension is refused and the page says "The hold cannot be extended: another member has it on reserve." beside the clock. When the route supplies no `onExtend`, the timer draws no extend button and its non-extendable text states that the hold cannot be extended.

**Reviewed for:** Does each route that draws a hold timer show a warning before expiry and state in text when the hold can be extended, including the non-extendable text and no extend button when the route supplies no `onExtend`? Look at the route with the hold set to expire within a minute and at a timer whose route supplies no `onExtend`.

### Announce a Hold Only at Its Thresholds

**ID:** `litespec/packs/svelte/ext/public-surfaces#announce-a-hold-only-at-its-thresholds`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A hold timer MUST announce only at the warning threshold, at thirty seconds, at ten seconds and at expiry, through a status region that does not hold the clock.

**Rationale:** A clock that is a live region speaks every second and makes the page unusable for a screen reader, while a person who hears nothing never learns that the hold is about to end. Four fixed moments tell the person what they need and nothing else, and the timer role keeps the clock available on request.

**Example:** The clock carries the `timer` role, which is not a live region. The status region says "Time is running out: 1:00" at the warning threshold, then "0:30 left" and "0:10 left", and "The hold has expired." at expiry.

**Reviewed for:** Does the timer keep its clock out of a live region and speak only at the four moments? Read the rendered markup and listen with a screen reader.

### Draw One Main Region and a Skip Link in a Public Shell

**ID:** `litespec/packs/svelte/ext/public-surfaces#draw-one-main-region-and-a-skip-link-in-a-public-shell`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A public page MUST hold exactly one main landmark, a skip link that moves focus into it, and a navigation landmark whose current link carries `aria-current="page"`.

**Rationale:** A person who uses a keyboard or a screen reader reaches the content in one step when the page names its regions, and the WAI-ARIA Authoring Practices landmark guidance asks for one main region and a labeled navigation. The skip link replaces a long run of tab stops with one.

**Example:** The library start page draws "Skip to main content" first, a header with the library name and a navigation row of "Catalog", "Opening hours", "My loans" and "Events" with "Catalog" as the current page, one main region and a footer. Embedded in a host page iframe with `embedded` set, the same shell fills the host frame, keeps its one main region, draws the route's `banner` and `footer` snippets when the route supplies them, and sets no color of its own, so the host page's tenant theme tokens apply inside the frame as well.

**Reviewed for:** Does the rendered page hold one main landmark, a first skip link that lands in it, and a navigation landmark that marks the current page? Check the page with the keyboard alone. Draw the shell embedded in a host frame and confirm it fills the frame, keeps one main region, and draws no color of its own.

### Keep Public Navigation Visible on Narrow Screens

**ID:** `litespec/packs/svelte/ext/public-surfaces#keep-public-navigation-visible-on-narrow-screens`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A public shell MUST wrap its navigation into a second row below 40rem and not hide it behind a menu button.

**Rationale:** A public page has few links, and a person who has never seen it needs them at once. A menu button hides the only way onward and adds a tap before the first useful one.

**Example:** At 390 px the shell shows the brand on the first row and "Catalog", "Opening hours", "My loans" and "Events" on the second, with no menu button.

**Reviewed for:** Does the shell show every navigation link at 390 px without opening a menu? Look at the page at phone width.

### Mark a Void Ticket in Words and Draw No Code

**ID:** `litespec/packs/svelte/ext/public-surfaces#mark-a-void-ticket-in-words-and-draw-no-code`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A ticket that is void MUST say in words that it is not valid, without drawing its code graphic.

**Rationale:** A code that still scans after the ticket was cancelled lets a person in on a ticket the product refused, and a status shown only by color is lost on a printout. The word and the missing graphic both survive a black and white printer.

**Example:** A cancelled reading-room reservation shows the banner "This ticket was cancelled. It is not valid for entry." above the same title and facts, and draws no code graphic.

**Reviewed for:** Does a void ticket carry a banner in words and no code graphic, on screen and in print preview? Draw the ticket in each state.

### Draw the Reference Code as Selectable Text

**ID:** `litespec/packs/svelte/ext/public-surfaces#draw-the-reference-code-as-selectable-text`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A ticket MUST draw its reference code as selectable text in every state, whether or not it also draws a code graphic.

**Rationale:** A person who cannot scan the graphic reads the code out or copies it, and a desk that cannot scan types it. A code held only as an image is unreadable to a screen reader and cannot be searched.

**Example:** The reading-room reservation prints `RR-2612-4471-0093` as text under the graphic, and the same text stays when the ticket is used.

**Reviewed for:** Is the reference code text that can be selected in every ticket state? Select it on the page and in print preview.

### Check Tenant Colors Before a Theme Is Saved

**ID:** `litespec/packs/svelte/ext/public-surfaces#check-tenant-colors-before-a-theme-is-saved`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A product that accepts tenant brand colors MUST check each text pair at 4.5:1 and each large-text and interface-component pair at 3:1 before it saves the theme, comparing the unrounded ratio.

**Rationale:** A tenant picks colors for how they look in a logo, and a pair that misses the minimum makes the product unreadable for people with low vision. WCAG 2.2 success criterion 1.4.3 sets 4.5:1 for text and 3:1 for large text, and success criterion 1.4.11 sets 3:1 for interface components. WCAG does not round, so a ratio of 4.499 fails 4.5. The public shell sets no color of its own and inherits the tenant theme tokens from the nearest ancestor, so a theme that passes this check reads the same on a standalone public page and inside an embedded frame.

**Example:** A tenant sets its foreground to `#777777` on white. The guard shows 4.47:1 against the 4.5:1 minimum, refuses the theme, and offers `#767676` as the nearest passing foreground.

**Reviewed for:** Does the route that saves tenant colors refuse a pair under its minimum and name the failing pair in words? Submit a theme with a failing pair.

## Conventions

### Show a Hold's Phase as a Word

**ID:** `litespec/packs/svelte/ext/public-surfaces#show-a-holds-phase-as-a-word`

**Strength:** default

**Applies to:** artifact: component

**Default:** A hold timer shows its phase as a word beside the clock, such as the time remaining, the warning text or the expired text, and never by color alone.

**Replacement:** A project that draws the phase another way, such as an icon with a text label, records that way in its design notes and applies it to every hold.

**Reviewed for:** Does each hold timer state its phase in words and not by color alone? Look at the timer in the normal, warning and expired phases.

### Use the Frame Width Tokens in a Public Shell

**ID:** `litespec/packs/svelte/ext/public-surfaces#use-the-frame-width-tokens-in-a-public-shell`

**Strength:** default

**Applies to:** artifact: component

**Default:** A public shell sizes its main region with the frame width token of 80rem or the form-body width token of 40rem.

**Replacement:** A project that needs another width sets it as a token in its application stylesheet and uses that token in every public shell.

**Reviewed for:** Does the main region of each public page use a width token and no literal width? Read the shell markup.

### Hide Ticket Actions When It Prints

**ID:** `litespec/packs/svelte/ext/public-surfaces#hide-ticket-actions-when-it-prints`

**Strength:** default

**Applies to:** artifact: component

**Default:** A ticket removes its actions, its shadow and its background when printed and draws black on white.

**Replacement:** A project that prints on tinted stock records the print colors it uses and applies them to every ticket.

**Reviewed for:** Does the printed ticket show the title, the status, the facts and the reference code, and none of the actions? Open the print preview.

## Dependencies

Packages: None.

Related extensions: None.

Guides: None.
