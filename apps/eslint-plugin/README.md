# The LiteSpec Lint Plugin

Lint rules for Svelte frontends. Raw colors live only in `app.css`, route
files import only components, domain pieces, app glue, module entry points,
and generated contracts, assertions stay const, blocks carry no style
element, pair sideways scroll with hidden vertical overflow or a keyboard
region, switch layout at the medium or large container width, a route
renders the page template its screen names, direction classes stay logical,
dates never come from a date-only literal, and blocks never import module
internals or routes.

## Use

```js
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
```

## Rules

| Rule | Refuses | Scope |
|:---|:---|:---|
| `@litespec/no-raw-color` | hex color literals (`#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`) and functional color literals (`rgb()`, `rgba()`, `hsl()`, `hsla()`, `oklch()`, `oklab()`). The option `{ allowFiles: ["<path>", ...] }` allows files matched by exact suffix or by a `*` wildcard path, with `/` separators, so a file that must write raw colors names itself in the config. | every `src/**/*.svelte` and `src/**/*.ts` of the app except `app.css` and files named in `allowFiles` (excluding import/export sources and `href="#..."` anchors) |
| `@litespec/route-imports` | a route file importing anything other than `#lib/components/ui/`, `#lib/components/blocks/`, `#lib/domain/`, `#lib/app/`, the app's `#lib/modules/<module>/index.ts` entry points, `@tanstack/svelte-query`, `@sveltejs/kit`, `$app/*`, `./$types`, the generated contract files (a specifier ending in `.generated`, optionally followed by one extension such as `.generated.ts`), i18n and stylesheets. A dynamic `import()` with a static string source is checked the same way. `#lib/app/` is allowed in route files (the generated contracts, i18n and session helpers a route reads), except `#lib/app/api/`, which no page file (`+page.*`) may import; layout files may import `#lib/app/api/`. The option `{ allow: ["<source>", ...] }` adds import sources to that list: an entry without a wildcard matches one source exactly, and an entry that ends in `/*` or `*` matches by prefix. | `src/routes/**` |
| `@litespec/no-non-const-assertions` | a type assertion other than `as const` (`as string`, `as unknown`, `<string>value`) | `src/routes/**`, `src/lib/modules/**`, `src/lib/domain/**`, except `*.generated.ts` and `src/lib/app/api/**` |
| `@litespec/no-style-element` | a `<style>` element | `src/routes/**`, `src/lib/components/blocks/**`, `src/lib/domain/**/*.svelte`, `registry/blocks/**` |
| `@litespec/no-unpaired-overflow-x` | `overflow-x-auto` or `overflow-x-scroll` on an element without `overflow-y-hidden` on the same element and without `role="region"` and a non-negative `tabindex` (`tabindex="0"`); `tabindex="-1"` does not count, because Tab cannot reach it | `src/lib/components/blocks/**`, `src/lib/domain/**/*.svelte`, `registry/blocks/**` |
| `@litespec/no-sm-container-in-blocks` | the `@sm:` container variant, including inside a `cn(...)` call in a `class` attribute | `src/lib/components/blocks/**`, `src/lib/domain/**/*.svelte`, `registry/blocks/**` |
| `@litespec/logical-direction` | a physical direction class where a logical one exists: `pl-*`, `pr-*`, `ml-*`, `mr-*`, `scroll-p[lr]-*`, `scroll-m[lr]-*`, `left-*`, `right-*`, `text-left`, `text-right`, `float-*`, `clear-*`, `border-l`, `border-r` and their `-*` forms, `rounded-l`, `rounded-r`, `rounded-tl`, `rounded-tr`, `rounded-bl`, `rounded-br` and their `-*` forms, with any variant, leading `!` or `-`. Tokens inside an arbitrary value are not refused. A physical class held in a same-file `const` string binding is refused where the class value reads that name (`const c = "pl-4"` used as `class={c}` or passed to `cn(...)`); `let` values and imported or prop names are not resolved. | `src/lib/components/blocks/**`, `src/lib/domain/**/*.svelte` (the recommended config); the UI Registry enables it for `registry/blocks/**` and `apps/registry/src/**` |
| `@litespec/no-iso-date-constructor` | `new Date("YYYY-MM-DD")` or `Date.parse("YYYY-MM-DD")` with a date-only string literal. A date-only string held in a variable and passed to either call is out of scope: the rule reads only the literal written at the call. | every `src/**/*.svelte` and `src/**/*.ts` of the app |
| `@litespec/block-imports` | a block file importing `#lib/modules/*` or a route file under `src/routes/*` | `src/lib/components/blocks/**`, `registry/blocks/**` |
| `@litespec/route-layout-vocabulary` | in a route, a class that sets spacing (`m*`, `p*`, `gap-*`, `space-*`), a width or height (`w-*`, `h-*`, `min-*`, `max-*`), typography (`text-<size>`, `font-*`, `leading-*`, `tracking-*`), a color, a border, a radius, a shadow, an arbitrary value, or an inline `style`. Arrangement classes (`flex`, `grid`, `grid-cols-*`, `items-*`, `justify-*`) are allowed, as are utilities that set no color: `text-` alignment, wrapping and overflow forms, `border-collapse`, `border-separate` and `border-spacing-*`, `bg-` sizing, position, repeat, attachment, clip, origin and gradient forms, `outline-` style, width and offset forms, and `decoration-` style and thickness forms. Variants and `!` are ignored when the class is read. A template literal is read through its static text. The rule does not apply under `src/lib/domain/`, where a component may style itself. | `src/routes/**/*.svelte` |
| `@litespec/route-template` | a route that implements a screen whose page template it does not render. It reads the screen from the route's `litespec` mark and the template from the generated screen contract (`src/lib/app/screen-contracts.generated.ts`, written by `litespec sync`). Takes no options. When a generated contract file exists, a `+page.svelte` with no `litespec` screen mark, or whose mark names no entry in the contract, is refused. Only when no contract file exists at all does the rule pass silently. | `src/routes/**/+page.svelte` |
| `@litespec/no-block-outer-margin` | on the root element of a UI Registry item, an outer margin (`m*`, `mx-*`, `my-*`, `mt-*`, `mb-*`, `ms-*`, `me-*`, negative forms, `mx-auto`) or a fixed width (`w-<number>`, `w-px`, `w-[...]`). Only the root of a component with one root is read; each branch of a top-level `{#if}` counts. | `src/lib/components/blocks/**/*.svelte`, `registry/blocks/**/*.svelte` |
| `@litespec/block-chrome` | on the root of a UI Registry item whose `meta.ownsChrome` is `false` in `registry/registry.json`, a frame: a border (`border`, `border-<width>`, `border-x`), a shadow, a ring, or a card background on a rounded root. An item with no `ownsChrome` value is not checked. Option `registryPath` names the registry file; without it the file is found by walking up from the linted file. | `src/lib/components/blocks/**/*.svelte`, `registry/blocks/**/*.svelte` |

## Layout Rules

The four layout rules keep a route to content and keep a UI Registry item to
its own content. A finding is an error. A route composes a template and passes it
content; the template or a layout primitive (Stack, Cluster, Grid, Split,
Section) sets the spacing and the width.

Route vocabulary. A route in a Claimwick expense list sets its own gap:

```svelte
<!-- src/routes/expenses/+page.svelte: refused -->
<div class="mt-4 space-y-2">...</div>

<!-- the list template owns the rhythm, the route passes content -->
<ListPage title="Expenses">...</ListPage>
```

Route template. A route that implements a list screen renders `ListPage`. The
route marks its screen, and the template comes from the generated screen
contract, so the rule needs no options:

```svelte
<!-- src/routes/expenses/+page.svelte: refused unless the route renders ListPage -->
<script module lang="ts">
  export const litespec = { implements: "screen/claimwick-app.expense-list" } as const satisfies LiteSpecMark;
</script>

<ListPage title="Expenses">...</ListPage>
```

Outer margin. A UI Registry item keeps its root to its own content, so the
parent sets the gap and the root fills its container:

```svelte
<!-- registry/blocks/MetricStrip.svelte: refused on the root -->
<section class="mx-auto w-96">...</section>

<section class="w-full max-w-prose">...</section>
```

Block chrome. An item whose usage contract says it owns no chrome leaves the
frame to its region, so its root draws no card frame:

```svelte
<!-- an item with meta.ownsChrome: false -->
<div class="rounded-md border bg-card">...</div>
```

Each message names the replacement: the theme in `app.css`, one of the
allowed route import sources, the type at the declaration, the class
attribute, the logical class (`ps-4` for `pl-4`, `text-end` for `text-right`),
hidden vertical overflow or the region role and `tabindex="0"` pair, the
`@md:` or `@lg:` container variant, the date built from its parts, or props
from the composing route.
