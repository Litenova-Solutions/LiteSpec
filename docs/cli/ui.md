# Manage UI Registry (`litespec ui`)

`litespec ui` inspects, installs, diffs, and upgrades copy-in Svelte **UI Registry items** shipped offline inside the LiteSpec release (`registry/registry.json` and `registry/blocks/`).

## Subcommands

```bash
litespec ui registry list [--root <consumer>] [--format json]
litespec ui registry show <item-name> [--root <consumer>]
litespec ui registry add <item-name...> [--frontend <name>] [--root <consumer>]
litespec ui registry diff [<item-name...>] [--frontend <name>] [--root <consumer>]
litespec ui registry upgrade [<item-name...>] [--frontend <name>] [--root <consumer>]
```

## What Each Subcommand Does

- **`list`:** Lists every core UI Registry item and any extension items unlocked by `selectedExtensions` in `.litespec/project.yaml`.
- **`show`:** Prints an item's files, regions, supported archetypes, dependencies, usage guidance, and pattern provenance.
- **`add`:** Copies the named item and its transitive `registryDependencies` into `src/lib/components/blocks/` inside the selected frontend. Extension items install only when the project selects their owning extension (for example `public-surfaces`).
- **`diff`:** Compares local consumer copies against the carried LiteSpec release so customizations stay visible.
- **`upgrade`:** Updates local copies cleanly when adopting a newer LiteSpec release.

## Exit Codes

- `0`: Subcommand succeeded.
- `1`: Unknown item, missing extension selection, or local conflict.
- `2`: Usage error or unreadable frontend configuration.
