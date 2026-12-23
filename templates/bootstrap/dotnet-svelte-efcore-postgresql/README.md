# __PROJECT__

A runnable starter for a __PROJECT__ product: a Health sample with check-ins,
a .NET API, a SvelteKit web app, and local and container runs. The records
under `.litespec/` hold the whole specification.

## Prerequisites

- .NET 11 SDK
- Node 24 and pnpm 11.28.5
- Docker with Compose v2 (for the container run)

## Run Locally

One command starts PostgreSQL, the API and the web app through the Aspire
AppHost, with Docker running and `pnpm install` done once:

```bash
dotnet run --project deploy/__NAMESPACE__.AppHost
```

It prints the Aspire dashboard link and starts the web app on
http://localhost:5173 and the API on http://localhost:5005 (OpenAPI at
`/openapi/v1.json`, health at `/health/ready`). PostgreSQL keeps its data in
a persistent volume, so recorded check-ins survive a restart.

The container images build and run without Aspire (web on port 3000, API on
port 5005):

```bash
docker compose -f deploy/compose.yaml up --build
```

`deploy/.env.example` lists the knobs (`API_PORT`, `WEB_PORT`,
`POSTGRES_PASSWORD`);
every knob already has a working default in
`deploy/compose.yaml`, so no file is needed. The web container reaches the API
as `http://api:8080` through `__NAMESPACE___BACKEND_URL`.

## Checks

```bash
dotnet build apps/api/__NAMESPACE__.slnx --configuration Release
pnpm --filter web check
pnpm --filter web lint
dotnet litespec model check --root .
dotnet litespec sync --root . --check
dotnet litespec agent sync --root . --check
```

`dotnet build` compiles the backend, `pnpm --filter web check` type-checks the web app, and `dotnet litespec model check` reports findings on the records and the code. `dotnet litespec agent sync --check` reports drift between the synced Svelte design skill and its source. With the stack running, `dotnet litespec verify --root .` runs the recorded probe against the API, and `pnpm --filter web test:routes` runs the route health sweep and the component stress checks against the web app: every route at desktop, 768px and mobile widths with no horizontal overflow, no unintended inner vertical scrollbar, no card nesting and no raw text leaks, still under reduced-motion rendering, plus the shared components at the 390px and 768px container widths.

## Web App

The web app composes handcrafted Svelte 5 routes from inline `shadcn-svelte` primitives under `src/lib/components/ui/`, the LiteSpec registry blocks under `src/lib/components/blocks/` (`AppShell`, `ShellTopbar`, `AuthPage`, `PageFrame`, `DataTable`, `TableToolbar`, `ConfirmDialog`, `StatusBadge`, `Combobox`, `DateInput`, `ChartCard`, `MetricStrip`, `WizardStepper`, `ReadinessChecklist`, `AttentionChips`, `BreakdownList`, `QueueList`, `CompanionSheet`, the table toolbar blocks, `table-helpers` and `client-table-query`, copied byte-identical from the LiteSpec registry), and the Health module pieces under `src/lib/modules/health/`. Add primitives with `npx shadcn-svelte@latest add` and copy further blocks from the LiteSpec registry. Every route binds its screen through `src/lib/app/screen-contracts.generated.ts`, renders through `PageFrame` with one `h1` per state, reads words from `src/lib/app/i18n/` with full `en`/`nl` parity, and carries the theme in `src/app.css` beside `mode-watcher`, with one global reduced-motion reset there so no non-essential motion runs under `prefers-reduced-motion: reduce`. Before designing a route, read `.agents/skills/litespec-svelte-design/SKILL.md` (installed by `litespec agent sync`) with the official `svelte-code-writer` and `shadcn-svelte` Tier A skills beside it.

## Layout

- `apps/api/` - the .NET backend: the solution, the shared kernel, the Health
  module, and the WebApi host.
- `apps/web/` - the SvelteKit web app: the home page, the check-ins list,
  and the check-in record page, all handcrafted from inline primitives and
  registry blocks against the generated screen contracts.
- `packages/api/` - the typed API client, generated from the OpenAPI document.
- `deploy/` - how the applications run together: the AppHost for local work
  and the container stack for production.
- `.litespec/` - the whole specification: the project file, the Health module
  records, the screens, and the cast.
