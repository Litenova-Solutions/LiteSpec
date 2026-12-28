# __PROJECT__ Agent Notes

<!-- generated:litespec -->
This project follows LiteSpec __LITESPEC_VERSION__: size small, shape server, stacks dotnet, svelte.
Persistence and extensions: postgresql with litepersist; extensions none.
Run these commands from the consumer root: `dotnet litespec sync`, `dotnet litespec check`, `dotnet litespec explain <rule-id>`, and `dotnet litespec verify`.
Start `dotnet litespec serve` once per session and call its MCP tools: `litespec_task_packet`, `litespec_check`, `litespec_impact`, `litespec_verify_slice`, and `litespec_explain_rule`.
<!-- /generated:litespec -->

## Modules and Verification

- Backend solution: `apps/api/__NAMESPACE__.slnx` (.NET 11, PostgreSQL 18, LitePersist, LiteBus 8.3+, LiteVerify).
- Reference module: `apps/api/Modules/Ordering/` (`__NAMESPACE__.Ordering`, `__NAMESPACE__.Ordering.Contracts`, `__NAMESPACE__.Ordering.Verification`).
- Frontend app: `apps/web/` (Svelte 5, SvelteKit, Tailwind CSS v4, shadcn-svelte, `@__SCOPE__/api`).
