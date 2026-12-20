# Formats

Every file a LiteSpec tool reads or writes has one format. Every format a person writes has one schema, a contract stating its exact shape, which the checking command and the editor both validate. The format list names each file, who writes it, its envelope, the command checking it, and its schema with a real example.

A consumer author uses the list to wire editor validation and to look up a field. A tool author uses it to find which command owns each file.

## Reference

People write YAML, and programs exchange JSON. A file a person edits is YAML: it states its `schemaVersion` and names its schema in a first-line `# yaml-language-server: $schema=<url>` comment, as `litespec/core/scope#write-every-hand-written-litespec-file-in-yaml` states. A file one program writes for another stays JSON.

Every schema lives in `schemas/` at the repository root, written as YAML in JSON Schema draft 2020-12, with an `$id` equal to its published URL. The copy at `https://litespec.dev/<version>/schemas/<file>` and the file in `schemas/` state the same contract, and the [validate](../maintain/validate.md) and [check](../tools/check.md) pages list the commands checking each file.

### Format List

| File | Written by | Syntax | Envelope | Schema |
|:---|:---|:---|:---|:---|
| `.litespec/project.yaml` | a person, first by `litespec init` | YAML | `schemaVersion: 2` | `litespec-project.schema.yaml` |
| Record files under `.litespec/` | a person | YAML | `type` | `record.schema.yaml` |
| `.litespec/glossary.yaml` | a person | YAML | `schemaVersion: 2` | `glossary.schema.yaml` |
| `litespec.manifest.yaml` in the LiteSpec repository | a LiteSpec maintainer | YAML | `schemaVersion: 6` | `litespec-manifest.schema.yaml` |
| `.litespec/proof/checks/*.json` | a drill or harness | JSON | one check result | `check-result.schema.yaml` |
| Generated backend and frontend files (`*.generated.cs`, `*.generated.ts`, `*.generated.svelte`) | `litespec sync` | C#, TypeScript, Svelte | sealed generated file header | none |
| `--format json` output, the book data, `docs/reference/provisions.json` and `docs/reference/pages.json` | the tools | JSON | the command's own shape | none |

### Manifest Schema

| Item | Value |
|:---|:---|
| File | `schemas/litespec-manifest.schema.yaml` |
| Validates | `litespec.manifest.yaml` in the LiteSpec repository |
| Checked by | `litespec-maintain validate` |
| Published URL | `https://litespec.dev/<version>/schemas/litespec-manifest.schema.yaml` |

The schema states every field, and the table above names the file, the target, the checker, and the URL. Read the full shape at [litespec-manifest.schema.yaml](../../schemas/litespec-manifest.schema.yaml).

### Consumer Project Schema

| Item | Value |
|:---|:---|
| File | `schemas/litespec-project.schema.yaml` |
| Validates | `.litespec/project.yaml` in a consumer repository |
| Checked by | `litespec check`, and `litespec-maintain validate` for the template copy |
| Published URL | `https://litespec.dev/<version>/schemas/litespec-project.schema.yaml` |

The schema states every field, and the table above names the file, the target, the checker, and the URL. Read the full shape at [litespec-project.schema.yaml](../../schemas/litespec-project.schema.yaml). The [project file](project-file.md) shows how the file is written and validated, with a complete example and the validation messages.

### Record Schema

| Item | Value |
|:---|:---|
| File | `schemas/record.schema.yaml` |
| Validates | The record file of each consumer record page and the frontmatter of each document |
| Checked by | `litespec check` |
| Published URL | `https://litespec.dev/<version>/schemas/record.schema.yaml` |

The schema carries one page variant per record type and page style, with the identifier patterns and shared shapes beside the variants in `$defs`. Read the full shape at [record.schema.yaml](../../schemas/record.schema.yaml). The [record folders](folders.md) list where each record type lives, and the [consumer templates](../../templates/consumer/README.md) show every field of each type.

### Use-Case Input Fields

Each entry under `inputs` on a use-case record carries explicit structured metadata, so a renderer never guesses intent from prose. The schema requires `name`, `meaning`, `type`, `origin`, and `classification`, allows the optional fields in the table, and allows no other field.

| Field | Values | Default and effect |
|:---|:---|:---|
| `name` | a non-empty string | required |
| `meaning` | a non-empty string | required |
| `type` | `text`, `integer`, `decimal`, `money`, `boolean`, `date`, `date-time`, `duration`, `email`, `choice`, `id`, `list`, `object`, `file` | required; the type decides the companion fields |
| `identifies` | a record identifier or `aggregate/<module>.<aggregate>#<part>` | required when `type` is `id`, and forbidden on every other type |
| `role` | `target`, `actor`, `scope` | names the part an identifying input plays when several identifiers stand on one use case |
| `held` | `opaque` | requires `identifies`; the module stores and passes the identifier without loading, querying, or reasoning about the named aggregate |
| `items` | one scalar item shape or one row shape | required when `type` is `list`, and forbidden on every other type |
| `fields` | two or more scalar contract fields | required when `type` is `object`, and forbidden on every other type |
| `choices` | one or more unique non-empty strings | required when `type` is `choice`, and forbidden on every other type |
| `contentTypes` | one or more unique media type strings | required when `type` is `file`, and forbidden on every other type |
| `maxSize` | a number with a `B`, `KB`, `MB`, or `GB` unit | required when `type` is `file`, and forbidden on every other type |
| `storage` | a file storage object | requires `type: file`; states the tenant-scoped path, whether the bytes are scanned before use, and how long the file is kept |
| `unique` | `true`, `false` | whether the input value must be unique |
| `required` | `true`, `false` | whether the caller must supply the input |
| `optional` | `true`, `false` | `false`; an optional input is never validated as required |
| `nonEmpty` | `true`, `false` | `false`; a validator emits a count check only when `true` on a required collection |
| `source` | `body`, `route`, `query`, `session`, `header`, `clock`, `system` | `body` on a command and `query` on a query when omitted |
| `min`, `max` | number | inclusive numeric bounds, emitted verbatim by the validator |
| `exclusiveMin`, `exclusiveMax` | number | exclusive numeric bounds, emitted verbatim by the validator |
| `minLength`, `maxLength` | integer | string length bounds, emitted verbatim by the validator; `minLength` is `0` or more and `maxLength` is `1` or more |
| `validationStatus` | `400`, `422` | `422` defers an empty identity check to the domain rule instead of the HTTP `400` path |
| `rules` | a list of rule identifiers | the rules that check the input |
| `origin` | `caller`, `claim`, `derived`, `verified-claim` | required |
| `verifiedBy` | an `entry-point/<name>` or `external-system/<name>` identifier | required when `origin` is `verified-claim`, and forbidden on every other origin |
| `classification` | `public`, `internal`, `personal`, `sensitive` | required |
| `sign` | `money-in-positive`, `money-out-positive` | allowed only when `type` is `money` or `decimal` |
| `shape` | a `shape/<module>.<name>` identifier | the reusable input shape the input follows |
| `discriminator` | a non-empty string | the field whose value selects the variant of an object input |
| `variants` | a list of variants, or one object naming the discriminator field and the list | requires `type: object` |

An input with `source: session`, `source: clock`, or `source: system` is server-bound. Generation excludes every server-bound input from the HTTP request record and the query-string record, and binds the value from the verified session or server context inside the endpoint, so a session account identifier never stands on a client DTO.

Claimwick declares the needed bounds on the input itself: a priority input carries `min: 1` and `max: 5`, a tags input carries `optional: true`, and an identity input that the domain rule refuses with `422` carries `validationStatus: 422`.

### Pipeline Policy Fields

A use-case record declares its pipeline policies as closed structured fields under `access`, `idempotency`, `audit`, and `consistency`, never as prose a renderer must scrape.

```yaml
access:
  grant: permission/manage-tasks
  tenant: none
  tenantReason: "Public summary endpoint has no tenant boundary."
  recentSignInWindow: PT15M
  orSystem: true
idempotency:
  mode: create-conflict
audit:
  level: required
  category: tenant-configuration
  targetKind: todo-list
  targetProperty: TodoListId
  reasonSource: runtime
consistency:
  mode: atomic
  patience: PT30S
```

| Field | Values | Rule |
|:---|:---|:---|
| `access.grant` | a permission identifier, `self(permission/<name>)`, `signed-in`, `anonymous`, or `system` | the permission that admits the caller |
| `access.tenant` | `own`, `cross`, `public`, `none` | `tenantReason` is stated when the value is `none` or `cross` |
| `access.recentSignInWindow` | an ISO 8601 duration or a `setting/` identifier | emits the recent-sign-in policy, for example `AccessPolicies.RecentSignIn(...)` |
| `access.runsAs` | `system` | the system execution identity calls the use case; the schema forbids it beside a `system` or `anonymous` grant |
| `access.orSystem` | `true`, `false` | `true` emits `AccessPolicies.SystemOr(...)` beside the grant |
| `idempotency.mode` | `key`, `state`, `none`, `create-conflict` | `key` requires `key` and `scope`, `state` requires `recognizedBy`, and `none` requires `reason` |
| `idempotency.replay` | `returns-first-result`, `refuses`, `acts-again` | allowed only when `mode` is `key` or `state`; `create-conflict` never replays a cached result and reaches the domain uniqueness rule instead |
| `audit.level` | `required`, `optional`, `none` | `level` and `targetKind` are required at every level, and `category` is also required at `required` and `optional`; at `none`, `category`, `target`, `targetProperty`, `reasonSource`, `auditTargetTemplate`, `auditTargetConditional`, `auditTargetFromOutput`, `reasonTemplate`, and `reasonFromOutput` are forbidden, and `properties` remains allowed |
| `audit.category` | a fixed category value such as `tenant-configuration` | the audit category the use case writes under; required at `required` and `optional`, and forbidden at `none` |
| `audit.targetKind`, `audit.targetProperty` | `targetKind` is a non-empty string and `targetProperty` names a message property | `targetKind` is required at every level including `none`, and `targetProperty` is forbidden at `none`; a strongly typed identifier target emits the identifier value, for example `command.TodoListId.Value.ToString()` |
| `audit.reasonSource` | `runtime` or `message.<PropertyName>` | `runtime` omits the static reason extraction and the handler supplies the reason at runtime; a message property extracts the reason from that property; forbidden at `none` |
| `audit.properties` | a list of unique non-empty field names | the field names the audit trail records for the use case; allowed at every level including `none` |
| `consistency.mode` | `atomic`, `per-record` | the consistency mode of the command |
| `consistency.patience`, `consistency.holdDuration` | ISO 8601 duration | each parses to a strictly positive duration; a zero or negative value is a `hold-duration-invalid` finding |

### Event Visibility and Job Kind

An event record (`domain-event`, `module-event`, or `integration-event`) declares `visibility` from the closed set `domain`, `module`, `integration`. When the field is omitted, the record type decides the default: a domain event defaults to `domain`, a module event defaults to `module`, and an integration event defaults to `integration`. A declared visibility that contradicts the record type, or a reaction that triggers on an event at the wrong boundary, is an `event-visibility-mismatch` finding. An event at `integration` visibility forbids a domain-only value object such as `money` on a payload field, because the field crosses a module boundary as primitive wire values instead; that shape is an `integration-event-value-invalid` finding.

A job record declares `kind` from the closed set `scheduled`, `one-off`, `recurring-command`, `fan-out-worker`. A `scheduled` job requires a `schedule`, and a `one-off` job forbids a `schedule`. A `recurring-command` job carries one recurring schedule and one command effect, and generation emits `[SingleInstancePass]` with an `ExecutionIdentity.System` command factory. A `fan-out-worker` job emits only the schedule constants and the registration hook, and a hand-written background worker owns the fan-out work. A schedule or effect shape that contradicts the declared kind is a `job-kind-invalid` finding. The [finding codes](finding-codes.md) page states the meaning and fix for each of these codes.

### Shared Refusal Namespace

A refusal identifier takes the form `refusal/<module>.<name>`. The shared kernel namespace is `refusal/shared.<name>`, written `shared.*` in prose, and a refusal set declares it with `scope: shared` beside the `module` and `aggregate` scopes. The shared catalog is read from `behavior/shared/refusals.yaml` or `behavior/refusals.yaml`, and the shared kernel owns each `shared.*` code rather than any single module. A shared kernel refusal declared inside a module refusal file, or one that collides with a module refusal code, is a `shared-refusal-invalid` finding, so a kernel value-object refusal never collides with a module-prefixed code.

### Handover-Ready Generated Source Code

Generated code keeps the explicit enterprise layout of `litespec/core/principles#generate-handover-ready-enterprise-source-code`: one architectural concern per file across `Inputs/`, `Outputs/`, `Definitions/` per policy concern, `*Validator`, `*Parser` and `*Parsed`, and separated module, outbox, and store wiring. A generated file stays readable and maintainable by a human team offline, without LiteSpec or AI tooling. When generated output is wrong, the fix sharpens the YAML primitive or the renderer precision; generation never collapses files or deletes a pipeline boundary to reduce file count. `litespec sync` mirrors this rule into the generated region of a consumer `AGENTS.md`, in the same words as Factory Law item 6 of the root `AGENTS.md`.

### Glossary Schema

| Item | Value |
|:---|:---|
| File | `schemas/glossary.schema.yaml` |
| Validates | The project glossary, by default `.litespec/glossary.yaml` |
| Checked by | `litespec check` |
| Published URL | `https://litespec.dev/<version>/schemas/glossary.schema.yaml` |

The schema states every field, and the table above names the file, the target, the checker, and the URL. Read the full shape at [glossary.schema.yaml](../../schemas/glossary.schema.yaml).

### Check Result Schema

| Item | Value |
|:---|:---|
| File | `schemas/check-result.schema.yaml` |
| Validates | Each JSON file a drill or harness writes under `.litespec/proof/checks/`, or under `paths.checkResults` |
| Checked by | `litespec check`, which reports `proof-invalid` for a file that fails it |
| Published URL | `https://litespec.dev/<version>/schemas/check-result.schema.yaml` |

A check result is program output, so it stays JSON, while the schema is YAML like every other schema. The [check](../tools/check.md) page shows how a result proves the record it names.

## Notes

A schema states one exact shape per release, with no compatible range between releases. A consumer adopting a later release takes in every difference at that moment, under `litespec/core/authoring#publish-each-release-as-a-complete-contract` and `litespec/core/authoring#exclude-cross-release-compatibility-work`. When the published copy and the repository copy disagree, the repository copy wins, since every check reads `schemas/` from the checkout its own tool belongs to.
