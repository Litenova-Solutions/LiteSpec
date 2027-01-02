# Screen Contracts

Every browser screen connects a LiteSpec YAML screen record to a Svelte 5 screen component, generated TypeScript contracts, and typed backend operations.

## Generated Contract Files

Running `litespec sync` writes deterministic TypeScript artifacts from the `.litespec/` model:

- `packages/api/src/litespec/refusals.ts`: Refusal code constants and per-locale refusal dictionaries consumed by `@liteui/analyzer` (`LU1007`) and screen error handlers.
- `packages/api/src/litespec/permissions.ts`: Permission identifier constants matching backend authorization rules.
- `apps/web/src/lib/app/litespec-records.ts`: `LiteSpecMark` type and valid screen/use-case identifiers.
- `apps/web/src/lib/app/navigation.generated.ts`: Navigation groups, labels, and routes derived from the entry point record.
- `apps/web/src/lib/app/screen-contracts.generated.ts`: Per-screen contracts listing offered use cases, permissions, states, and target screens.

## Screen Marks and Traceability

Each screen file under `src/screens/*Screen.svelte` or `src/generated/screens/*Screen.generated.svelte` declares its implementing screen record in a module script:

```svelte
<script module lang="ts">
  import type { LiteSpecMark } from '#lib/app/litespec-records.ts';

  export const litespec = { implements: 'screen/storefront-web.orders' } as const satisfies LiteSpecMark;
</script>
```

The `fe-reader` static analyzer reads every screen mark and every `@scope/api` operation call so `litespec check` catches unimplemented screens, undeclared use-case calls, unknown refusal codes, and unknown permissions without running a browser.

## Archetype to LiteUI Page Frame Mapping

LiteSpec maps each screen record `archetype` statically to one sealed LiteUI page frame from `@liteui/svelte`:

| Screen Archetype | LiteUI Page Frame |
|:---|:---|
| `home`, `dashboard`, `report` | `DashboardPage` |
| `list` | `ListPage` |
| `detail` | `DetailPage` |
| `settings` | `SettingsPage` |
| `form`, `wizard`, `workbench`, `custom` | `WorkbenchPage` |

Running `litespec sync --scaffold screen/<id>` creates a starting LiteUI screen file using the mapped frame and screen mark.
