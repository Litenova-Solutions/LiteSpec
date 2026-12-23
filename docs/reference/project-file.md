# Project File

`.litespec/project.yaml` is the single minimal record of what a consumer project selected: its name, size, shape (`server`, `client-only`, or `records-only`), stacks, closed persistence binding, selected extensions, and pinned release. `litespec sync` derives all backend and frontend generation targets automatically by convention from the project model with zero manual `sync:` dialect knobs.

## Reference

The [supported scope](../core/scope.md) page lists which sizes, shapes, stacks, and extensions a project selects from. The [stacks](../core/stacks.md) page shows what selecting a stack applies. The [init](../tools/init.md) page shows how a new file is written, and the [check](../tools/check.md) page shows how the file is validated and how paths feed the project model. Terms such as stack, shape, size, extension, and preset follow the [glossary](glossary.md).

### File Location and Schema

| Item | Value |
|:---|:---|
| Path | `.litespec/project.yaml` at the consumer root |
| Schema | `schemas/litespec-project.schema.yaml` (`schemaVersion: 2`) |
| Template | `templates/consumer/project.yaml` in the release the tool carries |
| Presets | `templates/presets/dotnet-svelte.yaml`, `templates/presets/records.yaml` |

`litespec init` merges the template with one preset, and fills the size, name, and reviewed release. `litespec check` validates the written file against the schema, then runs the closed-world selection checks below.

### Top-Level Fields

The schema states every top-level field with its type and presence; read it at [litespec-project.schema.yaml](../../schemas/litespec-project.schema.yaml).

### The `layers` Object

Factory projects (`shape: server` or `shape: client-only`) claim all four layers (`intent`, `behavior`, `implementation`, `proof`) with practice `litespec`. Only `shape: records-only` omits `implementation` and `proof`, and a `records-only` repository contains no `apps/` source directory. The `own` layer practice and the `marks` knob do not exist in `schemaVersion: 2`: code marks are locked to XML documentation tags (`<implements>`, `<proves>`, `<follows>`).

### The `project` Object

The schema states the project name (`project.name`). `litespec init` sets it from `--name`, or from the root folder name when `--name` is omitted. `litespec sync` derives solution, project, and namespace stems directly from `project.name`.

### The `stackConfig.dotnet` Object

`stackConfig.dotnet` names the closed .NET persistence pair under `persistence`: one of `provider: postgresql` with `orm: marten`, `provider: sqlite` with `orm: efcore`, or `provider: postgresql` with `orm: efcore` (`--persistence efcore-postgresql`). Any other provider and ORM pair fails schema validation and fails loudly at sync time. Optional path overrides (`modules`, `kernel`, `platform`, `webapi`, `worker`) follow the closed solution layout.

### Convention-Derived Sync Targets

`schemaVersion: 2` removes the manual `sync:` array and all dialect knobs (`requestSuffix`, `responseSuffix`, `endpointStyle`, `recordStyle`, `exceptionConstructor`, `moneyWireAmount`, `sessionBinder`, `martenTenancy`, `schemaPerModule`, `indexStrategy`, `zodExportPattern`, `floorplanImport`, and related style switches). `litespec sync` derives every applicable `SyncTarget(Kind, Stack, Path, Namespace, PersistenceDialect)` automatically from `project.name`, `stacks`, `stackConfig.dotnet.persistence`, `selectedExtensions`, and `frontends`.

### The `ui` and `frontends` Objects

A controlled Svelte workspace declares each frontend under `frontends` (`name`, `path`, `platform: svelte`, `entryPoint`, `audience`, `client`, `routeSuite`, `visualGoldens`, `ui`) and optional workspace UI settings under `ui` (`package`, `limits.offers`, `breadcrumbs`, `actions`, `copy` with `locales`, `acronyms`, and `properNouns`).

### The `refusals`, `tenancy`, `verify`, and `dependencies` Objects

- `refusals`: declares generic refusal codes (`forbidden`, `invalidInput`, `notFound`), HTTP `statuses`, client `aliases`, and `composed` templates.
- `tenancy`: declares `criterion` and `tenant` glossary term for multi-tenant deployments.
- `verify`: declares `baseUrl`, `uiBaseUrl`, `signIn`, `values`, `valuesFrom`, `headers`, `cleanup`, `tests`, `withheld`, `filmstrip`, `ui`, `persistence`, and `production` targets for full verification.
- `dependencies.licenses`: lists SPDX license identifiers accepted without an admitting decision.

### The `structure.extensions` Object

`structure.extensions` declares additive project folders outside `src/Modules/` and `src/Hosts/`. Each entry names `path`, literal `reason`, explicit non-wildcard role suffixes under `files` (such as `*Upgrade.cs`; `*` and `*.cs` are banned everywhere), and `subfolders` (`none` or `concept`).

### A `selectedExtensions` Entry

Each entry declares an extension `id` from the four shipped extensions (`delivery`, `ai-mcp`, `realtime`, `public-surfaces`) and the `criterion` that was met.

### A Complete Example

This example shows a `schemaVersion: 2` project file written for release `7.0.0`:

```yaml
# yaml-language-server: $schema=https://litespec.dev/7.0.0/schemas/litespec-project.schema.yaml
schemaVersion: 2
project:
  name: shop
size: small
shape: server
stacks:
- dotnet
- svelte
layers:
  intent: litespec
  behavior: litespec
  implementation: litespec
  proof: litespec
reviewedLiteSpecVersion: 7.0.0
paths:
  docs: .litespec
  behaviorDocs: .litespec/behavior
  testRoots:
  - apps/api/tests
stackConfig:
  dotnet:
    modules: apps/api/src/Modules/*
    kernel: apps/api/src/Shop.Kernel
    platform: apps/api/src/Shop.Platform
    persistence:
      provider: postgresql
      orm: marten
frontends:
- name: web
  path: apps/web
  platform: svelte
  ui:
    profile: application-balanced
    globalCss: apps/web/src/app.css
selectedExtensions: []
```
