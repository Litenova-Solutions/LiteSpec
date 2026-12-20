# __PROJECT__ Agent Notes

<!-- generated:litespec -->
This project follows LiteSpec __LITESPEC_VERSION__: size small, shape server, stacks dotnet, svelte.
Persistence and extensions: postgresql with marten; extensions none.
Run these commands from the consumer root: `dotnet litespec sync`, `dotnet litespec check`, and `dotnet litespec verify`.
Start `dotnet litespec serve` once per session and call the four MCP tools: `litespec_task_packet`, `litespec_check`, `litespec_impact`, and `litespec_verify_slice`.
Hand-written code belongs only in the eight hand-written slots of the 8-Slot Hand-Written Taxonomy: four partial hooks (aggregate root behavior, custom cross-field validation, custom non-declarative handler, custom module adapter wiring) and four pure slots (domain entities, values, policies, and rare domain services; complex read-model projections and SQL readers; external adapters, migrations, and schema upcasters; custom UI domain widgets and non-declarative proofs). Every other generated file is sealed.
Generated source code is handover-ready enterprise source code (`litespec/core/principles#generate-handover-ready-enterprise-source-code`): manufacture idiomatic, high-cohesion DDD, CQRS, and LiteBus files that a human team can own offline without LiteSpec or AI. Keep one architectural concern per file (`Inputs/`, `Outputs/`, `Definitions/*`, `*Validator`, `*Parser`/`*Parsed`, separated wiring); fix YAML explicitness and renderer precision rather than collapsing or deleting generated boundaries to reduce file count.
<!-- /generated:litespec -->
