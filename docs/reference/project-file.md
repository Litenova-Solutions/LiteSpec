# Project File

`.litespec/project.yaml` is the single record of what a consumer project selected: its size, shape, stacks, extensions, paths, and pinned release. A consumer project is an application repository built against one pinned release. The team edits the file when the selection changes, and validates it with `litespec model check` before relying on it.

## Reference

The [supported scope](../core/scope.md) page lists which sizes, shapes, stacks, and extensions a project selects from. The [stacks](../core/stacks.md) page shows what selecting a stack applies. The [init](../tools/init.md) page shows how a new file is written, and the [model](../tools/model.md) page shows how the file is validated and how paths feed the project model. Terms such as stack, shape, size, extension, and preset follow the [glossary](glossary.md).

### File Location and Schema

| Item | Value |
|:---|:---|
| Path | `.litespec/project.yaml` at the consumer root |
| Schema | `schemas/litespec-project.schema.yaml` in the pinned release |
| Template | `templates/consumer/project.yaml` in the release the tool carries |
| Presets | `templates/presets/dotnet-svelte.yaml`, `templates/presets/records.yaml` |

`litespec init` merges the template with one preset, and fills the size, name, and reviewed release. `litespec model check` validates the written file against the schema, then runs the selection checks below. The model builder reads the paths, `stackConfig`, size, shape, and stacks from the same file.

### Top-Level Fields

The schema states every top-level field with its type and presence; read it at [litespec-project.schema.yaml](../../schemas/litespec-project.schema.yaml). `litespec model check` checks the selection, and the model builder reads the size, shape, stacks, layers, and paths from the same file.

### The `layers` Object

The schema states the layers a project claims and the practice each follows; the [supported scope](../core/scope.md#layer-claims) states what each claim covers. `litespec model check`, the book, `litespec rules`, and the analyzers report only the claimed layers.

### Explanation Files

Explanation files are optional and for people. Each explanation file restates its record in plain words beside the record file.

### The `project` Object

The schema states the project name. `litespec init` sets it from `--name`, or from the root folder name when `--name` is omitted.

### The `proof` Object

The schema states the step classes that tune how the model builder confirms proof claims. The model builder reads both lists when it confirms the project's proof claims.

### The `dependencies` Object

The schema states the licenses the project accepts. A shipped package under any other license pairs with an admitting decision naming it.

### The `screenshots` Object

The schema states the gallery folders and the capture file-name pattern. The model builder reads the captures from those folders.

### The `refusals` Object

The schema states the codes the derived generic results carry and the statuses, aliases, and composed templates the project declares. The model builder reads them when it derives the generic results and when proof confirmation matches a test's asserted status or client code to a declared refusal.

### The `paths` Object

The schema states every location the tools read, with its default. The model builder reads the records, tests, contracts, operations files, optional `apiClient` shared package root (such as `packages/api`, receiving shared `refusals.ts`, `permissions.ts`, and `use-case-hooks.generated.ts` across multi-frontend workspaces), and optional `seeds` directories holding development seeds or fixtures carrying seeds marks from these paths.

### The `stackConfig.dotnet` Object

The schema states the .NET projects the model builder reads, with their defaults. The `modules` pattern expands to every matching folder, so `apps/api/src/Modules/*` reads one project per module; a single project holding every module stays allowed as `apps/api/src/*.Modules`. Every other `*` in one segment expands to the first folder matching it. The `kernel` project holds the business values every module speaks, and the `platform` project holds the technical capabilities.

### The `ui` Object

The schema states the optional shared UI settings of the workspace: the `package` field naming the one shared UI package with its `name`, `path`, and `publicExports` entry points, and the screen composition `limits`, breadcrumb, action, and copy settings the checks read. A workspace with no controlled web frontend omits the object. `litespec model check` validates the declared shape and the paths it names.

### A `frontends` Entry

The schema states every field of a frontend entry, including `name`, `path`, `platform`, `entryPoint`, `audience` (`session`, `capability-token`, `device-key`, or `static`), `client`, `routeSuite`, `visualGoldens`, and `ui`. The model builder reads each frontend directory, route suite, and visual goldens from it, and `litespec model check` checks the platform value against the stacks the project names and the stylesheet path.

### The `tenancy` Object

The schema states the `criterion` saying why one deployment serves many separate customers and the `tenant` glossary term naming one tenant. A product serving one customer omits the object. `litespec model check` reports a `tenant` term no record holds, and treats the tenant identity on each command and query of a use case with `access.tenant` of `own` as implied rather than as an undeclared input.

### The `verify` Object

The schema states how the verify commands reach the running product: `baseUrl` for the API host, `signIn` for the requests that sign one cast person in with `{person}` standing for the person id without its `person/` prefix, `values` for the fixed values a probe names as `{name}`, and `headers` for the headers sent on every sign-in and probe request, `uiBaseUrl` for the web UI host the full-verification `ui-audit` stage opens, and `filmstrip` for the shell command the full-verification `filmstrip` stage runs from the consumer root to render the cast-seeded filmstrip.

`valuesFrom` names a command whose JSON object output overlays fixed values with values such as seeded record identities, `cleanup` names an optional shell command run after all probes complete with `LITESPEC_BASE_URL` set, `persistence.command` names the persistence harness, and `production` names the compose file, environment file, address, optional `migrate` command, `health` path, and `paths` the production smoke requests. `uiBaseUrl` and `filmstrip` are optional: `--ui-url` overrides `uiBaseUrl` for one full run, and a full-verification stage whose key is absent records `skipped`. A project without black-box verification omits the object. In Claimwick, `signIn` holds one `GET /auth/development/{person}` request, so a probe written `as: person/ava` runs with Ava's session.

### The `sync` Object

The schema states the files `litespec sync` writes from the records: one target per `kind` and `stack`, each naming `path`, plus C# `namespace` for `dotnet`. Optional target options configure `placement` (`contracts` or `domain`), `visibility` (`public` or `internal`), `allowNewInContracts`, `accessPoliciesNamespace`, `dbContext`, `persistenceDialect` (`relational`, `hybrid-sqlite`, `marten-standard`, or `marten-module-store`), `schemaPerModule`, `martenTenancy` (`row-level` or `session`), `indexStrategy` (`index` or `duplicate-field`), `endpointStyle` (`map` or `map-endpoint`), `sessionBinder`, `recordStyle` (`positional` or `init-properties`), `exceptionConstructor` (`parameterless`, `message`, `message-and-id`, or `parameterized`), `moneyWireAmount` (`string` or `number`), `assertionScope`, `clockAbstraction` (`time-provider`, `execution-context`, or `handled-clock`), `pagingStyle` (`offset` or `opaque-cursor`), `portStubPath`, `messengerInterface`, `zodExportPattern` (default `z{Pascal}Body`), `notFoundException`, `actingAccountInterface`, `actingAccountClaimInput`, `actingAccountGuidMember`, `requestSuffix`, `responseSuffix`, `sessionIdConversion` (`direct` or `from-method`), `nullableSession`, `returnStyle` (`results-problem` or `ok-only`), `baseClass`, `collectorInterface`, `classPrefix`, `emitBaseTypes`, `loadRequiredStyle` (`generic` or `factory-with-id`), `emitStoreAll`, `tenantParamStyle` (`guid` or `typed-id`), `eraseReturnType` (`int` or `tuple`), `subscriberNameAttribute`, `systemIdentityExpression`, `fromCodeHierarchy`, `floorplanImport`, `mcpCallType`, `mcpResultStyle` (`ok` or `json-error`), and `connectionContextFields`.

The schema supports 48 kinds: `refusal-codes`, `permissions`, `event-decisions`, `closed-sets`, `module-wiring`, `cast`, `typed-ids`, `aggregate-states`, `domain-events`, `domain-exceptions`, `marten-repositories`, `efcore-repositories`, `pipeline-definitions`, `use-case-messages`, `webapi-transport`, `svelte-use-case-hooks`, `calculation-examples`, `aggregate-transitions`, `scenario-harness`, `efcore-configurations`, `marten-configurations`, `read-models`, `contract-events`, `rule-tables`, `persistence-registry`, `validators`, `parsers`, `settings-accessors`, `aggregate-transition-guards`, `mcp-tools`, `scope-lookups`, `read-model-projectors`, `cross-module-readers`, `outbox-wiring`, `reaction-dispatch`, `recurring-jobs`, `telemetry-wiring`, `scenario-tests`, `browser-scenario-harness`, `command-handlers`, `query-handlers`, `external-systems`, `notifications`, `screen-data-slices`, `screen-forms`, `screen-shells`, `withheld-tests`, and `stored-contracts`.

For a .NET stack, `path` and `namespace` accept `{module}` or `{Module}` placeholders. For `screen-data-slices` and `screen-forms`, `path` holds `{screen}` for the kebab-case screen slice folder name, and `screen-shells` resolves inside a Svelte frontend's `src/` folder; the [Sync](../tools/sync.md) page states what each target writes.

### A `selectedExtensions` Entry

The schema states the extension id and the criterion that was met. The seven extension ids the pinned release ships are `ai-mcp`, `check-in`, `compat`, `delivery`, `plans`, `public-surfaces`, and `realtime`. `litespec model check` refuses an id the pinned release does not ship, and lists the known ids.

### Placeholders and the Init Fill

The template names the project as `__PROJECT__` in paths and package names, such as the .NET kernel and platform project folders. `litespec init` fills every `__PROJECT__` value with the `--name` value, or with the root folder name when `--name` is omitted. After writing the file, it prints `Next step: dotnet litespec model check`.

`litespec model check` treats a leftover placeholder as an error and names each one:

```text
.litespec/project.yaml: template placeholder '__PROJECT__' is not filled [litespec/core/scope#select-a-size-a-shape-and-stacks]
```

A preset with no controlled web frontend, such as `records`, carries no shared UI settings, so `litespec init` removes the `ui` object from the written file in that case.

### A Complete Example

This example shows the file `litespec init --preset dotnet-svelte --size small --name shop` writes from the template and the `dotnet-svelte` preset, run against release `7.0.0`. The preset selects shape `server`, stacks `dotnet` and `svelte`, and one `svelte` frontend `web` at `apps/web`.

```yaml
# yaml-language-server: $schema=https://litespec.dev/7.0.0/schemas/litespec-project.schema.yaml
schemaVersion: 1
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
screenshots:
  galleries:
  - apps/web/test-results/gallery
  pattern: '{route}--{theme}--{width}.png'
paths:
  docs: .litespec
  behaviorDocs: .litespec/behavior
  testRoots:
  - apps/api/tests
stackConfig:
  dotnet:
    modules: apps/api/src/Modules/*
    kernel: apps/api/src/shop.Kernel
    platform: apps/api/src/shop.Platform
frontends:
- name: web
  path: apps/web
  platform: svelte
  ui:
    profile: application-balanced
    globalCss: apps/web/src/app.css
selectedExtensions: []
```

The [init](../tools/init.md) page lists each preset; the `records` preset selects shape `server`, the `intent` and `behavior` layers, and no stacks or frontends.

### Validation Errors

`litespec model check` validates the project record, the pinned release, the stacks, the extensions, and the frontends. The messages below are quoted from the validator. The schema check runs first, so a wrong type or an unknown field reports a schema problem before any of these messages appear.

| Mistake | Message |
|:---|:---|
| A placeholder is left in the file | `.litespec/project.yaml: template placeholder '__PROJECT__' is not filled [litespec/core/scope#select-a-size-a-shape-and-stacks]` |
| The installed release and the reviewed release differ | `.litespec/project.yaml: reviewedLiteSpecVersion '3.0.0' does not match the installed LiteSpec tool release 7.0.0; install the reviewed release with 'dotnet tool update LiteSpec.Cli --version 3.0.0' and 'dotnet tool restore' for the .NET tool, or rerun the install script in the project root for the standalone binary, or re-review the contract and record 7.0.0` |
| The reviewed release is missing | `.litespec/project.yaml: missing 'reviewedLiteSpecVersion'; the installed LiteSpec tool release is 7.0.0` |
| A stack id is unknown | `.litespec/project.yaml: stack 'rails' is not a stack the pinned LiteSpec release ships [litespec/core/scope#select-a-size-a-shape-and-stacks]` |
| A client-only project names a backend stack | `.litespec/project.yaml: shape 'client-only' names backend stack 'dotnet'; a client-only project names no backend stack [litespec/core/scope#select-a-size-a-shape-and-stacks]` |
| A server names zero or two backend stacks | `.litespec/project.yaml: stacks name 0 backend stacks; name exactly one of dotnet [litespec/core/scope#select-a-size-a-shape-and-stacks]` |
| An extension id is unknown | `.litespec/project.yaml: extensions 'search' is not an extension in the pinned LiteSpec release; known ids are ai-mcp, check-in, compat, delivery, plans, public-surfaces, realtime` |
| A frontend declares no platform | `.litespec/project.yaml: frontend 'web' declares no 'platform'; one of svelte is required [litespec/core/scope#select-a-size-a-shape-and-stacks]` |
| A frontend names a stack the project does not select | `.litespec/project.yaml: frontend 'web' platform 'svelte' is not a stack the project names in stacks [litespec/core/scope#select-a-size-a-shape-and-stacks]` |
| A frontend directory does not exist | `.litespec/project.yaml: frontend 'web' path 'apps/web' does not exist; the checks for that frontend read nothing` |
| A configured path does not exist | `.litespec/project.yaml: paths.docs 'docs' does not exist; the page scan finds no record to check` |

The last row stands for every configured path: the message names the field, the missing path, and the check that goes quiet. The docs root, the glossary, each frontend directory, and each frontend stylesheet all report in this shape.

## Notes

The fields are stated in `schemas/litespec-project.schema.yaml` and the consumer template. The init behavior follows `apps/cli/src/LiteSpec.Cli/Init/InitCommand.cs`. The validation messages follow `apps/cli/src/LiteSpec.Cli/Model/Consumer/ProjectFileChecks.cs` and `apps/cli/src/LiteSpec.Cli/Model/Consumer/GlossaryChecks.cs`. The path defaults follow `apps/cli/src/LiteSpec.Cli/Model/Configuration/ConsumerConfig.cs`. The presets are `templates/presets/dotnet-svelte.yaml` and `templates/presets/records.yaml`, read with `templates/consumer/project.yaml`. Example sections stay within 120 words. The project file carries no setting for that bound.
