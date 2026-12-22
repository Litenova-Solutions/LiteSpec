# The LiteSpec Lint Plugin

Lint rules for Svelte frontends. Raw colors live only in `app.css`, route
files import only components, product pieces, screen slices, app glue, module entry points,
and generated contracts, assertions stay const, blocks carry no style
element, pair sideways scroll with hidden vertical overflow or a keyboard
region, switch layout at the medium or large container width, a route
renders the page template its screen names, direction classes stay logical,
dates never come from a date-only literal, blocks never import module
internals or routes, reads go through the generated client with its query
keys, state derives instead of syncing in effects, forms build on the
shared creator, refusals dispatch with a fallback, gated screens check
their permission, route scripts stay thin, lib folders stay closed, names stay specific, and files stay within their line budget.

## Use

```js
import litespec from "@litespec/eslint-plugin";

export default [...litespec.configs.recommended];
```

## Rules

| Rule | Refuses | Scope |
|:---|:---|:---|
| `@litespec/no-raw-color` | hex color literals (`#rgb`, `#rgba`, `#rrggbb`, `#rrggbbaa`) and functional color literals (`rgb()`, `rgba()`, `hsl()`, `hsla()`, `oklch()`, `oklab()`). The option `{ allowFiles: ["<path>", ...] }` allows files matched by exact suffix or by a `*` wildcard path, with `/` separators, so a file that must write raw colors names itself in the config. | every `src/**/*.svelte` and `src/**/*.ts` of the app except `app.css` and files named in `allowFiles` (excluding import/export sources and `href="#..."` anchors) |
| `@litespec/route-imports` | a route file importing anything other than `#lib/components/ui/`, `#lib/components/blocks/`, `#lib/components/product/`, `#lib/screens/`, `#lib/app/`, the app's `#lib/modules/<module>/index.ts` entry points, `@tanstack/svelte-query`, `@sveltejs/kit`, `$app/*`, `./$types`, the generated contract files (a specifier ending in `.generated`, optionally followed by one extension such as `.generated.ts`), i18n and stylesheets. A dynamic `import()` with a static string source is checked the same way. `#lib/app/` is allowed in route files (the generated contracts, i18n and session helpers a route reads), except `#lib/app/api/`, which no page file (`+page.*`) may import; layout files may import `#lib/app/api/`. The option `{ allow: ["<source>", ...] }` adds import sources to that list: an entry without a wildcard matches one source exactly, and an entry that ends in `/*` or `*` matches by prefix. | `src/routes/**` |
| `@litespec/no-non-const-assertions` | a type assertion other than `as const` (`as string`, `as unknown`, `<string>value`) | `src/routes/**`, `src/lib/modules/**`, `src/lib/components/product/**`, `src/lib/screens/**`, except `*.generated.ts` and `src/lib/app/api/**` |
| `@litespec/no-style-element` | a `<style>` element | `src/routes/**`, `src/lib/components/blocks/**`, `src/lib/components/product/**/*.svelte`, `registry/blocks/**` |
| `@litespec/no-unpaired-overflow-x` | `overflow-x-auto` or `overflow-x-scroll` on an element without `overflow-y-hidden` on the same element and without `role="region"` and a non-negative `tabindex` (`tabindex="0"`); `tabindex="-1"` does not count, because Tab cannot reach it | `src/lib/components/blocks/**`, `src/lib/components/product/**/*.svelte`, `registry/blocks/**` |
| `@litespec/no-sm-container-in-blocks` | the `@sm:` container variant, including inside a `cn(...)` call in a `class` attribute | `src/lib/components/blocks/**`, `src/lib/components/product/**/*.svelte`, `registry/blocks/**` |
| `@litespec/logical-direction` | a physical direction class where a logical one exists: `pl-*`, `pr-*`, `ml-*`, `mr-*`, `scroll-p[lr]-*`, `scroll-m[lr]-*`, `left-*`, `right-*`, `text-left`, `text-right`, `float-*`, `clear-*`, `border-l`, `border-r` and their `-*` forms, `rounded-l`, `rounded-r`, `rounded-tl`, `rounded-tr`, `rounded-bl`, `rounded-br` and their `-*` forms, with any variant, leading `!` or `-`. Tokens inside an arbitrary value are not refused. A physical class held in a same-file `const` string binding is refused where the class value reads that name (`const c = "pl-4"` used as `class={c}` or passed to `cn(...)`); `let` values and imported or prop names are not resolved. | `src/lib/components/blocks/**`, `src/lib/components/product/**/*.svelte` (the recommended config); the UI Registry enables it for `registry/blocks/**` and `apps/registry/src/**` |
| `@litespec/no-iso-date-constructor` | `new Date("YYYY-MM-DD")` or `Date.parse("YYYY-MM-DD")` with a date-only string literal. A date-only string held in a variable and passed to either call is out of scope: the rule reads only the literal written at the call. | every `src/**/*.svelte` and `src/**/*.ts` of the app |
| `@litespec/block-imports` | a block file importing `#lib/modules/*` or a route file under `src/routes/*` | `src/lib/components/blocks/**`, `registry/blocks/**` |
| `@litespec/route-layout-vocabulary` | in a route, a class that sets spacing (`m*`, `p*`, `gap-*`, `space-*`), a width or height (`w-*`, `h-*`, `min-*`, `max-*`), typography (`text-<size>`, `font-*`, `leading-*`, `tracking-*`), a color, a border, a radius, a shadow, an arbitrary value, or an inline `style`. Arrangement classes (`flex`, `grid`, `grid-cols-*`, `items-*`, `justify-*`) are allowed, as are utilities that set no color: `text-` alignment, wrapping and overflow forms, `border-collapse`, `border-separate` and `border-spacing-*`, `bg-` sizing, position, repeat, attachment, clip, origin and gradient forms, `outline-` style, width and offset forms, and `decoration-` style and thickness forms. Variants and `!` are ignored when the class is read. A template literal is read through its static text. The rule does not apply under `src/lib/components/product/`, where a component may style itself. | `src/routes/**/*.svelte` |
| `@litespec/route-template` | a route that implements a screen whose page template it does not render. It reads the screen from the route's `litespec` mark and the template from the generated screen contract (`src/lib/app/screen-contracts.generated.ts`, written by `litespec sync`). Takes no options. When a generated contract file exists, a `+page.svelte` with no `litespec` screen mark, or whose mark names no entry in the contract, is refused. Only when no contract file exists at all does the rule pass silently. | `src/routes/**/+page.svelte` |
| `@litespec/no-block-outer-margin` | on the root element of a UI Registry item, an outer margin (`m*`, `mx-*`, `my-*`, `mt-*`, `mb-*`, `ms-*`, `me-*`, negative forms, `mx-auto`) or a fixed width (`w-<number>`, `w-px`, `w-[...]`). Only the root of a component with one root is read; each branch of a top-level `{#if}` counts. | `src/lib/components/blocks/**/*.svelte`, `registry/blocks/**/*.svelte` |
| `@litespec/block-chrome` | on the root of a UI Registry item whose `meta.ownsChrome` is `false` in `registry/registry.json`, a frame: a border (`border`, `border-<width>`, `border-x`), a shadow, a ring, or a card background on a rounded root. An item with no `ownsChrome` value is not checked. Option `registryPath` names the registry file; without it the file is found by walking up from the linted file. | `src/lib/components/blocks/**/*.svelte`, `registry/blocks/**/*.svelte` |
| `@litespec/no-raw-fetch` | a call to the global `fetch` (or `globalThis.fetch`) outside transport glue, so reads and writes go through the generated client in the product API package, which owns transport and refusal mapping. The app API client (`src/lib/app/api/**`), generated client files (`*.generated.ts`), and the server proxy hook (`src/hooks.server.ts`) keep their own fetch calls. Passing a fetch function as a value (`fetchFn`) is not a call and stands. | `src/**/*.svelte`, `src/**/*.ts`, except `src/lib/app/api/**` and `**/*.generated.ts` |
| `@litespec/no-manual-query-keys` | a hand-written query key array: a `queryKey: [...]` property value or a `*QueryKey` variable initialized with an array literal, in a route, screen, or module file. Query keys come from the generated query options and key functions in the product API package, so a prefetch and its readback share one cache entry. | `src/routes/**`, `src/lib/screens/**`, `src/lib/modules/**`, except `**/*.generated.ts` |
| `@litespec/no-legacy-svelte-stores` | an import from `svelte/store` or `$app/stores`, statically or through a dynamic `import()`. Component state lives in runes and app state reads through `$app/state` getters, so no file keeps a second reactivity model. | `src/**/*.svelte`, `src/**/*.ts` |
| `@litespec/no-state-sync-effect` | an `$effect` (or `$effect.pre`) whose whole body is one plain assignment of an identifier or member value into a variable the same file declares with `$state`. Derive the value with `$derived` instead. An effect that calls a function, guards a branch, writes to the document, or observes an external source states an action derivation cannot state, so it stands. | `src/**/*.svelte`, `src/**/*.svelte.ts` |
| `@litespec/module-entry-imports` | in a module or screen file, an import that reaches into another module past its `index` entry point (`#lib/modules/<module>/index.ts`), or into another screen slice. Imports inside the owning module or screen stay relative. | `src/lib/modules/**`, `src/lib/screens/**` |
| `@litespec/use-shared-form-creator` | a `<form>` element in a route, screen, or module component whose file imports no shared form creator (an imported name carrying the form word with a create, use, build, shared, super, or creator marker, such as `createExpenseForm`). Every web form builds on the shared Zod-backed form creator. | `src/routes/**/*.svelte`, `src/lib/screens/**/*.svelte`, `src/lib/modules/**/*.svelte` |
| `@litespec/exhaustive-refusal-handling` | a `switch` on a refusal code, status, kind, state, or problem value that omits a declared case or hides one behind a bare `default:` branch, or an else-if chain on one refusal code with no final `else` naming the remaining case. A page branches on the problem `code`, and every code is covered through a TypeScript never check or `ExhaustiveRefusalHandlers<T>`. | `src/routes/**`, `src/lib/screens/**`, `src/lib/modules/**` |
| `@litespec/route-permission-gate` | a route or screen component that implements a screen whose generated contract entry names permissions, while the file carries no permission gate (an identifier naming a permission or authorization check, or a plain `can`). The gate stands before the template renders, so a reader without the permission sees the refusal state. A screen with no permissions, no contract entry, or no contract file at all has nothing to gate. | `src/routes/**/*.svelte`, `src/lib/screens/**/*.svelte`, `src/lib/modules/**/screens/**` |
| `@litespec/thin-route-script` | in a `+page.svelte` instance script: a data call (`createQuery`, `createMutation`, `useQuery`, `useMutation`, `useQueryClient`), a `$state` declaration, or a function declaration. Screen logic lives in the screen slice under `src/lib/screens/{screen}/`; the route imports, props, derived wiring, and the rendered template stand, and the module script that marks the screen is not read. | `src/routes/**/+page.svelte` |
| `@litespec/closed-lib-folders` | a file under `src/lib/` outside the closed top-level folders `app/`, `components/`, `modules/`, `screens/` and `hooks/`, including a flat file directly in `src/lib/` such as `src/lib/utils.ts`. Each file sits in the folder that owns it. | `src/lib/**` |
| `@litespec/no-vague-names` | a file name or an exported name built on `utils`, `util`, `helper`, `helpers`, `common`, `shared`, `misc`, `manager` or `service`. Generated files, the sanctioned primitives under `src/lib/components/ui/` and `registry/blocks/`, and the shared form creator pattern keep their names. | `src/**/*.svelte`, `src/**/*.ts`, except `*.generated.ts`, `*.generated.svelte` and `*.generated.svelte.ts` |
| `@litespec/component-size-budget` | a non-generated `.svelte` component or `.ts` logic file past 300 lines outside `+page.svelte`. The option `{ max: <lines> }` sets the budget. | `src/**/*.svelte`, `src/**/*.ts`, except `+page.svelte` and generated files |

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
