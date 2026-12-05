---
schemaVersion: 2
package: "@claimwick/ui"
profile: application-balanced
tokens: tokens/claimwick.tokens.json
pageTypes:
  list-page: ListPage
  record-page: RecordPage
  form-page: FormPage
  work-page: WorkPage
---

# Claimwick Shared UI Package

Read this before composing anything. This package holds the brand tokens,
and only the tokens. Routes compose their page types from
`@litespec/ui-svelte` and read every label from the locale dictionaries.

## Baseline

The package carries no components. Page types, layout, fields and lint come
from `@litespec/ui-svelte` and `@litespec/eslint-plugin` at the versions
`apps/web/package.json` pins.

## Tokens

Values live in tokens/claimwick.tokens.json, in the W3C Design Tokens
format, version 2025.10. The file carries the light and dark schemes.
`src/styles/tokens.css` carries the Tailwind import and the base layer.
Change a value in the tokens file and nowhere else: a color written anywhere
else is a color nobody can theme and nobody can find.

## Page Types

The page types the Claimwick routes compose, each mapped to the
`@litespec/ui-svelte` component that implements it. A route composes exactly
one of them.

| Page type | Component | Use it when the user |
|:---|:---|:---|
| `list-page` | `ListPage` | Finds one record among many. The page shows the result count. |
| `record-page` | `RecordPage` | Acts on one record: its facts, its state, and the actions that state permits. |
| `form-page` | `FormPage` | Supplies the input of one command, with one primary action. |
| `work-page` | `WorkPage` | Clears one item by choosing one decision branch. |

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
