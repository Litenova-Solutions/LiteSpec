# The LiteSpec Lint Plugin

Lint rules for Svelte frontends. Raw colors live only in `app.css`, route
files import only components, domain pieces, app glue, module entry points,
and generated contracts, assertions stay const, blocks carry no style
element, scroll sideways only as keyboard regions, switch layout at the
medium or large container width, direction classes stay logical, dates never
come from a date-only literal, and blocks never import module internals or
routes.

## Use

```js
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
```

## Rules

| Rule | Refuses | Scope |
|:---|:---|:---|
| `@litespec/no-raw-color` | hex color literals (`#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`) and functional color literals (`rgb()`, `rgba()`, `hsl()`, `hsla()`, `oklch()`, `oklab()`) | every `src/**/*.svelte` and `src/**/*.ts` of the app except `app.css` (excluding import/export sources and `href="#..."` anchors) |
| `@litespec/route-imports` | a route file importing anything other than `#lib/components/ui/`, `#lib/components/blocks/`, `#lib/domain/`, `#lib/app/`, the app's `#lib/modules/<module>/index.ts` entry points, `@tanstack/svelte-query`, `$app/*`, `./$types`, the generated contract files, i18n and stylesheets. The option `{ allow: ["<source>", ...] }` adds exact import sources to that list. | `src/routes/**` |
| `@litespec/no-non-const-assertions` | a type assertion other than `as const` (`as string`, `as unknown`, `<string>value`) | `src/routes/**`, `src/lib/modules/**`, `src/lib/domain/**`, except `*.generated.ts` and `src/lib/app/api/**` |
| `@litespec/no-style-element` | a `<style>` element | `src/routes/**`, `src/lib/components/blocks/**`, `registry/blocks/**` |
| `@litespec/no-unpaired-overflow-x` | `overflow-x-auto` or `overflow-x-scroll` on an element without `role="region"` and `tabindex` | `src/lib/components/blocks/**`, `registry/blocks/**` |
| `@litespec/no-sm-container-in-blocks` | the `@sm:` container variant | `src/lib/components/blocks/**`, `registry/blocks/**` |
| `@litespec/logical-direction` | a physical direction class where a logical one exists: `pl-*`, `pr-*`, `ml-*`, `mr-*`, `scroll-p[lr]-*`, `scroll-m[lr]-*`, `left-*`, `right-*`, `text-left`, `text-right`, `float-*`, `clear-*`, `border-l`, `border-r` and their `-*` forms, `rounded-l`, `rounded-r`, `rounded-tl`, `rounded-tr`, `rounded-bl`, `rounded-br` and their `-*` forms, with any variant, leading `!` or `-`. Tokens inside an arbitrary value are not refused. | `src/lib/components/blocks/**` (the recommended config); the UI Registry enables it for `registry/blocks/**` and `apps/registry/src/**` |
| `@litespec/no-iso-date-constructor` | `new Date("YYYY-MM-DD")` with a date-only string literal | every `src/**/*.svelte` and `src/**/*.ts` of the app |
| `@litespec/block-imports` | a block file importing `#lib/modules/*` or a route file under `src/routes/*` | `src/lib/components/blocks/**`, `registry/blocks/**` |

Each message names the replacement: the theme in `app.css`, one of the
allowed route import sources, the type at the declaration, the class
attribute, the logical class (`ps-4` for `pl-4`, `text-end` for `text-right`),
the region role and tabindex pair, the `@md:` or `@lg:`
container variant, the date built from its parts, or props from the
composing route.
