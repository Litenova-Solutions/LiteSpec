# __PROJECT__ Agent Notes

<!-- generated:litespec -->
This project follows LiteSpec __LITESPEC_VERSION__: size small, shape server, stacks dotnet, svelte.
Persistence and extensions: postgresql with marten; extensions none.
Run these commands from the consumer root: `litespec sync`, `litespec check`, and `litespec verify`.
Start `litespec serve` once per session and call the four MCP tools: `litespec_task_packet`, `litespec_check`, `litespec_impact`, and `litespec_verify_slice`.
Run `litespec record rules <path>` before editing a file, and answer each judgment provision it returns.
The path-scoped rules live in `.agents/rules/`: open the file whose frontmatter paths cover the file you edit.
Record field rules for `.litespec/**/*.yaml` live in `.agents/rules/spec-writing.md`.
Route rules for the frontends live in `.agents/rules/ui-routes.md`.
Hand-written code belongs only in the eight hand-written slots of the 8-Slot Hand-Written Taxonomy: four partial hooks (aggregate root behavior, custom cross-field validation, custom non-declarative handler, custom module adapter wiring) and four pure slots (domain entities, values, policies, and rare domain services; complex read-model projections and SQL readers; external adapters, migrations, and schema upcasters; custom UI domain widgets and non-declarative proofs). Every other generated file is sealed.
Between a record and its explanation file, the record wins.
<!-- /generated:litespec -->
