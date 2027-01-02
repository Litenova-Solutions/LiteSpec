# Manage Records (`litespec record`)

`litespec record` creates, renames, queries, traces dependency edges across, and inspects governing rules for records under `.litespec/`.

## Subcommands

```bash
litespec record new <type> <name> [--module <module>] [--root <consumer>]
litespec record rename <old-id> <new-id> [--root <consumer>]
litespec record query [<id>] [--type <type>] [--search <text>] [--format json] [--root <consumer>]
litespec record edges [--module <module>] [--format json] [--root <consumer>]
litespec record rules <path | record-id | rule-id> [--all] [--full] [--root <consumer>]
litespec record rules --since <ref> [--root <consumer>]
```

## What Each Subcommand Does

- **`new`:** Scaffolds a schema-valid YAML record in its canonical folder, reserves its identifier, and prints matching compiled rules when creating a `decision`.
- **`rename`:** Renames a record identifier, moves its file when the path changes, and rewrites every incoming reference across `.litespec/` and source marks atomically.
- **`query`:** Inspects one record by identifier, filters records by `type`, or searches record text across the workspace.
- **`edges`:** Lists cross-module and external-system dependency edges derived directly from the Behavior records.
- **`rules`:** Resolves any file path, record ID, or rule ID to its owning `docs/architecture/*.md` guide, owning design skill (`litespec-domain-design`, `litespec-application-design`, `litespec-webapi-design`, `litespec-verification-design`, `litespec-svelte-design`, `litespec`), project conventions, live waivers, and active compiled Roslyn and CLI rules. Passing a rule ID (such as `LS2104`) prints the full rule definition via `explain`.

## Exit Codes

- `0`: Subcommand succeeded.
- `1`: Unknown record, rule, or target path.
- `2`: Usage error or unreadable consumer project.
