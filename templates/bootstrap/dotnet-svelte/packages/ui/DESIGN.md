---
schemaVersion: 2
package: "@__SCOPE__/ui"
profile: application-balanced
tokens: tokens/__SCOPE__.tokens.json
pageTypes:
  list-page: ListPage
  record-page: RecordPage
  home-page: HomePage
---

# __PROJECT__ shared UI package

Read this before composing anything. This package holds the brand tokens,
and only the tokens. Routes compose their page types from
`@litespec/ui-svelte` and read every label from the locale dictionaries.

## Baseline

The package carries no components. Page types, layout, fields and lint come
from `@litespec/ui-svelte` and `@litespec/eslint-plugin` at the versions
`apps/web/package.json` pins.

## Tokens

Values live in tokens/__SCOPE__.tokens.json, in the W3C Design Tokens
format, version 2025.10. The file carries the light and dark schemes.
`src/styles/tokens.css` carries the Tailwind import and the base layer.
Change a value in the tokens file and nowhere else: a color written anywhere
else is a color nobody can theme and nobody can find.

## Page Types

The page types the starter routes compose, each mapped to the
`@litespec/ui-svelte` component that implements it. A route composes exactly
one of them.

| Page type | Component | Use it when the user |
|:---|:---|:---|
| `list-page` | `ListPage` | Finds one record among many and opens it. |
| `record-page` | `RecordPage` | Acts on one record: its facts, its state, and the actions that state permits. |
| `home-page` | `HomePage` | Opens the sample and follows the link to the check-ins list. |

## Vocabulary

This package defines no composites. Name the `@litespec/ui-svelte` field or
value the page reaches for, one sentence each.

## Motion

Motion comes from the `@litespec/ui-svelte` theme tokens. When the reader
asks for reduced motion, movement becomes a fade of at most 120ms, and
nothing slides, scales or loops.

A number is never animated. The number is the answer.

## Browser Support

Baseline widely available: every platform feature this package and its
routes use has worked in every major browser for at least 30 months, or the
file that uses it carries a fallback beside it.
