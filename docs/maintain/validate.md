# Validate Repository (`litespec-maintain validate`)

`litespec-maintain validate` checks every authoring contract across the LiteSpec repository in parallel and reports exact file, line, and diagnostic code findings.

## Usage

```bash
dotnet run --project apps/maintain/src/LiteSpec.Maintain -- validate [--root <path>] [--format json] [--verbose]
```

## Contract Checks

1. **Generated freshness (`GENERATED_STALE`):** Runs the exact `litespec-maintain rules --check` comparison over all five generated artifacts.
2. **Link and anchor integrity (`LINK_BROKEN`, `ANCHOR_BROKEN`):** Verifies every relative Markdown link and `#anchor` across `docs/`, root documentation files, and `templates/skill/`.
3. **Plain-ASCII and prose rules (`PROSE_NON_ASCII`, `PROSE_PARAGRAPH_LENGTH`, `PROSE_BANNED_PHRASE`):** Enforces `WRITING.md` keyboard ASCII, paragraphs of at most 120 words, and zero filler phrasing.
4. **CLI and MCP surface parity (`COMMAND_SURFACE_DRIFT`, `SKILL_SURFACE_DRIFT`, `MANIFEST_ANALYZER_RULE`):** Verifies every command in `CliEntry.cs`, every MCP tool and cap in `ServeTools.cs`, and every `LSxxxx` citation in `docs/` matches the compiled source.
5. **Zero-residue guard (`RESIDUE_DETECTED`):** Rejects banned legacy dialect names, proprietary consumer names, and prose-provision boilerplate in active docs, templates, skills, and root files.
6. **Manifest, schemas, and starter contracts:** Validates `litespec.manifest.yaml`, `templates/consumer/project.yaml`, schema `$id` headers, analyzer version pin, and `templates/bootstrap/`.
