# The LiteSpec Lint Plugin

Lint rules for Svelte frontends. Layout comes from `@litespec/ui-svelte`,
never from utilities, arbitrary values, or inline styles.

## Use

```js
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
```

## Rules

| Rule | Refuses | Scope |
|:---|:---|:---|
| `@litespec/no-layout-utilities` | Tailwind layout and spacing utilities (`m-*`, `p-*`, `gap-*`, `space-*`, `flex*`, `grid*`, `w-*`, `h-*`, `size-*`, `min-*`, `max-*`, `col-*`, `row-*`, `items-*`, `justify-*`, `self-*`, `place-*`, `inset-*`, `top-*`, `left-*`, `right-*`, `bottom-*`) in any class attribute, `class={...}` expression, template string or `cn(...)`/`tv(...)` argument | every `src/**/*.svelte` and `src/**/*.ts` of the app; not `*.visual.svelte` |
| `@litespec/no-arbitrary-values` | any `-[...]` arbitrary value or arbitrary property | every app file including `*.visual.svelte` |
| `@litespec/no-raw-color` | hex color literals (`#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`) and functional color literals (`rgb()`, `rgba()`, `hsl()`, `hsla()`, `oklch()`, `oklab()`) | every `src/**/*.svelte` and `src/**/*.ts` of the app, including `*.visual.svelte` (excluding `tokens.generated.css`, `tokens.json`, import/export sources, and `href="#..."` anchors) |
| `@litespec/no-raw-styles` | class directives, style directives, `style=` attributes | every app file except `*.visual.svelte` |
| `@litespec/route-imports` | a route file importing anything other than `@litespec/ui-svelte`, the app's `#lib/modules/<module>/index.ts` entry points, `@tanstack/svelte-query`, `$app/*`, `./$types`, the generated navigation and records files, i18n and stylesheets | `src/routes/**` |
| `@litespec/visual-files-only-draw` | a form, input, button or page type component inside a `*.visual.svelte` file, or a file with no `<svg` or `<canvas` element | `**/*.visual.svelte` |

Each message names the replacement: `Stack`, `Inline`, a token, or a page
type region.
