# Android UI Primitives

**Stack:** android
**Concern:** frontend-ui

An Android screen names the same advisory archetype as a browser screen, and its `job`, `offers`, and `states` carry the same behavioral facts on both platforms. The archetype chooses no composable, layout, width, or style, so a phone screen draws with native views today and a later Compose package draws it with composables from those same facts. This page is for developers who build phone screens in the Android platform project, and it states that contract and the visual rules that keep every screen reading as one product.

## Concepts

### One Focused Screen per Job

Each Android screen under `Screens/` serves one job, stated in one sentence in the screen's `job` field and matched to one archetype by its `archetype`. The phone screen shows less than a desktop page, so a screen that tries two jobs shows neither well. A job that needs more actions splits into two screens with one step each.

The Claimwick expense list screen shows waiting expenses with search and open actions only. Filing a new expense is a second screen with its own focused form. The Claimwick approval screen shows one approval with approve, refuse, and history actions.

### The Screen Archetype Contract

An Android screen names exactly one archetype from the closed list the [screen archetypes page](../../core/ui-page-types.md) states: `home`, `list`, `detail`, `form`, `workbench`, `wizard`, `report`, `settings`, `auth`, `outcome`, `landing`, or `custom`. The archetype records the kind of job the screen serves and is the same vocabulary on every platform; it defines no regions, width, component, or layout. A screen whose intent no listed archetype describes names `custom`, which adds no rendering definition, and its `job`, `offers`, `states`, and `leadsTo` state what it shows and offers.

Android views are drawn by hand from the screen's `job`, `offers`, and `states`, so the behavioral contract stays one while the drawing moves from views to a later Compose package. The archetype selects none of that drawing: two screens naming the same archetype can render differently because their jobs and offers differ, on the phone and in the browser alike.

### Bottom Navigation and the Settings Hub

The app moves through bottom navigation with three to five primary destinations. The bar stays visible on top-level screens, and each destination opens its own stack. No drawer or sidebar carries primary navigation on the phone.

Settings live in a hub list that pushes one focused drill-down screen per configuration facet. Each drill-down edits one facet with one save path, and stacked multi-form cards stay off the phone screen. The path runs from hub to facet with at most one deeper level, and each level shows a back path.

The Claimwick app moves between home, documents, entries, and settings through four bottom destinations. Its business settings hub pushes one drill-down for invoicing details and another for senders, with numbering as the one deeper level under invoicing.

### Spacing, Target, Type, and Color Tokens

All visual values live in resources. Spacing follows 4dp, 8dp, 16dp, and 24dp steps, and touch targets stand at 48dp. Type styles and Material 3 color roles live in `styles.xml`, with the light value and the dark value behind each role. Screen code in `Screens/*.cs` sets no size, margin, or color of its own.

The Claimwick app pads list rows 16dp and separates sections 24dp, drawing amounts in the agreed money style from resources. Its approve control keeps the full 48dp target even where its visible shape runs smaller. Its warning banner reads the warning role, which resolves to its light value in day mode and its dark value at night.

### Phone Preview in Both Themes

Five screens cover the recurring jobs: shell with bottom navigation, list, record detail, settings drill-down, and form. The team previews each one on the standard emulator viewport at 1080 by 2400, in light and dark, before review.

| Screen | What the preview checks |
|:---|:---|
| Shell with bottom navigation | Destinations, bar visibility, and the workspace switcher |
| List | Row layout, search placement, and empty state |
| Record detail | Header, state badge, primary action, and peer views |
| Settings drill-down | Hub list, facet layout, and the save path |
| Form | Field rhythm, section breaks, and the footer bar |

The Claimwick team previews the expense list on the emulator in both themes before building the remaining screens. A new Claimwick report screen previews beside the list screen at 1080 by 2400 in light and dark. Each mobile screen carries the name of the same job its desktop counterpart serves, with fewer actions and a narrower layout, and each screen previews on the emulator in light and dark before review.

## Standards

### Name One Screen Archetype on Each Android Screen

**ID:** `litespec/packs/android/ui-primitives#name-one-screen-archetype-on-each-android-screen`

**Strength:** required

**Applies to:** artifact: record:screen

**Statement:** An Android screen MUST name one `archetype` from the closed list on the [screen archetypes page](../../core/ui-page-types.md), chosen to match its `job`.

**Rationale:** One advisory archetype per screen gives each screen one named job kind on every platform, so a phone screen and its browser counterpart can be compared and reviewed together. The value selects no composable, layout, width, or region, so the Android drawing still follows the screen's own `job`, `offers`, and `states`.

**Example:** The Claimwick expense list screen names `list`, and its phone drawing shows waiting expenses with search and open actions. The Claimwick approval screen names `workbench`, and its phone drawing shows one approval with approve, refuse, and history actions.

**Reviewed for:** Does every Android screen name one listed `archetype` that matches its `job`, with `custom` only when no listed archetype fits? Check each screen record beside its `job`, `offers`, and `states`.

### Refuse Inline Sizing in Screens

**ID:** `litespec/packs/android/ui-primitives#refuse-inline-sizing-in-screens`

**Strength:** required

**Applies to:** artifact: component

**Statement:** C# screen classes MUST NOT set pixel sizes, margins, or colors inline.

**Rationale:** An inline value bypasses the tokens review approved, so the screen drifts from the baseline one value at a time. Forcing each value through a named token gives each reviewer one place to check. The token files hold the approved rhythm while screens hold behavior.

**Example:** A Claimwick screen that needs wider padding adds a token to `dimens.xml` instead of setting pixels in `Screens/`. The next reader finds the value beside the other spacing steps.

**Checked by:** The Roslyn analyzer reports inline sizing in screen classes, and review refuses any `Screens/*.cs` change that sets a size, margin, or color.

## Conventions

None.
