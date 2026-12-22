# Public Surfaces

**Stack:** svelte

**Concern:** frontend-ui

Public Surfaces states the rules for pages a person reaches without signing in: an anonymous shell with no signed-in chrome, and a tenant theme that must stay readable. It owns two UI Registry items, `litespec-public-shell` and `litespec-theme-contrast-helpers`: a shell that frames an anonymous page, and the pure functions that check a tenant color pair before a theme is saved. A product whose pages all sit behind sign-in does not select it.

## Activation

Activation scope: `project`.

Applicable specification kinds: None.

You select `public-surfaces` when any of the following holds:

- A page that needs no sign-in draws its own header and navigation instead of the signed-in application frame.
- A tenant of the product sets its own brand colors and the product draws them.

## Baseline Relationship

This extension replaces no baseline provision. The UI Registry, its manifest fields and the rule that every route composes a page template stay under the [UI Package](../ui-package.md) page. A project that selects the extension installs its items with `litespec ui registry add`, which installs an extension item only for a project that names the extension in `selectedExtensions`. The items ship in no starter, and a core UI Registry item never imports one of them.

Selecting `public-surfaces` switches on no record type.

### The Public Shell

The public shell frames an anonymous page: a skip link, a header with brand and navigation, one main region, and a footer. It holds no hardcoded colors, so tenant theme variables flow by inheritance from the nearest ancestor. Optional `banner`, `locale`, and `footer` snippets let the route supply top notices, locale controls, and legal links without shell-owned copy.

### Tenant Colors

The theme contrast helpers compute the WCAG contrast ratio of a color pair and suggest a foreground that reaches the minimum, so a product can refuse a tenant theme before it saves it. The public shell adds no color of its own and inherits the tenant theme tokens from the nearest ancestor.

## Standards

### Draw One Main Region and a Skip Link in a Public Shell

**ID:** `litespec/packs/svelte/ext/public-surfaces#draw-one-main-region-and-a-skip-link-in-a-public-shell`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A public page MUST hold exactly one main landmark, a skip link that moves focus into it, and a navigation landmark whose current link carries `aria-current="page"`.

**Rationale:** A person who uses a keyboard or a screen reader reaches the content in one step when the page names its regions, and the WAI-ARIA Authoring Practices landmark guidance asks for one main region and a labeled navigation. The skip link replaces a long run of tab stops with one.

**Example:** The library start page draws "Skip to main content" first, a header with the library name and a navigation row of "Catalog", "Opening hours", "My loans" and "Events" with "Catalog" as the current page, one main region and a footer.

**Reviewed for:** Does the rendered page hold one main landmark, a first skip link that lands in it, and a navigation landmark that marks the current page? Check the page with the keyboard alone.

### Keep Public Navigation Visible on Narrow Screens

**ID:** `litespec/packs/svelte/ext/public-surfaces#keep-public-navigation-visible-on-narrow-screens`

**Strength:** required

**Applies to:** artifact: component

**Statement:** A public shell MUST wrap its navigation into a second row below 40rem and not hide it behind a menu button.

**Rationale:** A public page has few links, and a person who has never seen it needs them at once. A menu button hides the only way onward and adds a tap before the first useful one.

**Example:** At 390 px the shell shows the brand on the first row and "Catalog", "Opening hours", "My loans" and "Events" on the second, with no menu button.

**Reviewed for:** Does the shell show every navigation link at 390 px without opening a menu? Look at the page at phone width.

### Check Tenant Colors Before a Theme Is Saved

**ID:** `litespec/packs/svelte/ext/public-surfaces#check-tenant-colors-before-a-theme-is-saved`

**Strength:** required

**Applies to:** artifact: route

**Statement:** A product that accepts tenant brand colors MUST check each text pair at 4.5:1 and each large-text and interface-component pair at 3:1 before it saves the theme, comparing the unrounded ratio.

**Rationale:** A tenant picks colors for how they look in a logo, and a pair that misses the minimum makes the product unreadable for people with low vision. WCAG 2.2 success criterion 1.4.3 sets 4.5:1 for text and 3:1 for large text, and success criterion 1.4.11 sets 3:1 for interface components. WCAG does not round, so a ratio of 4.499 fails 4.5. The public shell sets no color of its own and inherits the tenant theme tokens from the nearest ancestor, so a theme that passes this check reads the same on every public page.

**Example:** A tenant sets its foreground to `#777777` on white. The guard shows 4.47:1 against the 4.5:1 minimum, refuses the theme, and offers `#767676` as the nearest passing foreground.

**Reviewed for:** Does the route that saves tenant colors refuse a pair under its minimum and name the failing pair in words? Submit a theme with a failing pair.

## Conventions

### Use the Frame Width Tokens in a Public Shell

**ID:** `litespec/packs/svelte/ext/public-surfaces#use-the-frame-width-tokens-in-a-public-shell`

**Strength:** default

**Applies to:** artifact: component

**Default:** A public shell sizes its main region with the frame width token of 80rem or the form-body width token of 40rem.

**Replacement:** A project that needs another width sets it as a token in its application stylesheet and uses that token in every public shell.

**Reviewed for:** Does the main region of each public page use a width token and no literal width? Read the shell markup.

## Dependencies

Packages: None.

Related extensions: None.

Guides: None.
