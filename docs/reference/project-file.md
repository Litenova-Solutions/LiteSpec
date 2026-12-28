# Project File Reference

Every LiteSpec consumer declares its release pin, scale, shape, stacks, extensions, and repository paths in `.litespec/project.yaml`, validated against `schemas/litespec-project.schema.yaml`.

## Minimal Example

```yaml
schemaVersion: 2
reviewedLiteSpecVersion: 7.0.0
project:
  name: Storefront
size: small
shape: server
stacks:
- dotnet
- svelte
selectedExtensions: []
paths:
  docs: .litespec
  modulesRoots:
  - apps/api/Modules
  webApiRoots:
  - apps/api/src/Hosts
  testRoots:
  - apps/api/Modules
stackConfig:
  dotnet:
    persistence:
      provider: postgresql
      orm: litepersist
```

## Core Fields

| Field | Required | Meaning |
|:---|:---|:---|
| `schemaVersion` | yes | Always `2`. |
| `reviewedLiteSpecVersion` | yes | Exact LiteSpec release reviewed by the repository (`7.0.0`). Triggers `release-drift` when the installed CLI disagrees. |
| `project.name` | yes | Display name of the product. |
| `size` | yes | `small` or `large`. |
| `shape` | yes | `server`, `client-only`, or `records-only`. |
| `stacks` | yes | Selected stacks from `litespec.manifest.yaml` (`dotnet`, `svelte`). |
| `selectedExtensions` | no | Project-scoped extensions (`delivery`, `ai-mcp`, `public-surfaces`). |
| `layers` | no | Explicit layer claims (`intent`, `behavior`, `implementation`, `proof`). Defaults to all layers for `server`. |
| `paths` | yes | Record root (`docs`) plus optional backend module, host, test, and frontend paths. |
| `stackConfig.dotnet.persistence` | yes for `dotnet` | Always `provider: postgresql` and `orm: litepersist`. |
| `frontends` | no | Configured Svelte frontend apps with `name`, `platform`, `path`, and OpenAPI `client` paths. |
