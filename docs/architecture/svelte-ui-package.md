# Svelte UI Package

LiteSpec frontends compose screens from three clean layers: upstream `shadcn-svelte` primitives (`bits-ui` + Tailwind CSS v4), copy-in **UI Registry items** installed through `litespec ui registry`, and product-specific domain components. Full implementation rules live in [Svelte UI Package Pack](../packs/svelte/ui-package.md) and [Components](../packs/svelte/components.md).

## Single Theme and Token Source

Define semantic design tokens once in the application stylesheet (`src/app.css`) inside the `litespec-tokens:start` / `litespec-tokens:end` block. Both light and dark themes draw from the same CSS custom properties, ensuring WCAG 2.2 AA contrast without ad-hoc hex colors or wrapper libraries.

## Copy-In UI Registry Items

Rather than wrapping upstream components inside a rigid npm package, LiteSpec publishes source-owned UI Registry items (`registry/registry.json` and `registry/blocks/`) copied directly into `src/lib/components/blocks/`:

- **Page Templates:** One default template per screen archetype (`dashboard`, `list`, `detail`, `form`, `settings`, `wizard`, `report`, `workspace`, `auth`, `status`, `custom`) with named `data-region` slots and state rendering (`ready`, `empty`, `loading`, `error`, `forbidden`, `not-found`).
- **Composable Blocks:** Focused data tables, filter toolbars, error summaries, confirmation dialogs, and activity timelines with zero outer margins (`@litespec/no-block-outer-margin`) and logical direction classes (`@litespec/logical-direction`).
- **CLI Management:** List, inspect, install, diff, and upgrade items offline using [`litespec ui`](../cli/ui.md).

## Visual and Accessibility Verification

Every screen and UI Registry item is verified in headless Chromium via Playwright and `@axe-core/playwright` across phone (`390px`), tablet (`768px`), and desktop (`1440px`) viewports in both light and dark themes, confirming zero console errors, zero horizontal overflow, keyboard navigation, and 44px touch targets on narrow screens.
