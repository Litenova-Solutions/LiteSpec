# The LiteSpec Lint Plugin

Lint rules for Svelte frontends. Raw colors live only in `app.css`, and
route files import only components, domain pieces, app glue, module entry
points, and generated contracts.

## Use

```js
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
```

## Rules

| Rule | Refuses | Scope |
|:---|:---|:---|
| `@litespec/no-raw-color` | hex color literals (`#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`) and functional color literals (`rgb()`, `rgba()`, `hsl()`, `hsla()`, `oklch()`, `oklab()`) | every `src/**/*.svelte` and `src/**/*.ts` of the app except `app.css` (excluding import/export sources and `href="#..."` anchors) |
| `@litespec/route-imports` | a route file importing anything other than `#lib/components/ui/`, `#lib/components/blocks/`, `#lib/domain/`, `#lib/app/`, the app's `#lib/modules/<module>/index.ts` entry points, `@tanstack/svelte-query`, `$app/*`, `./$types`, the generated contract files, i18n and stylesheets | `src/routes/**` |

Each message names the replacement: the theme in `app.css`, or one of
the allowed route import sources.
