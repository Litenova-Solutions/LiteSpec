# .NET Stack

**Stack:** dotnet
**Concern:** records

This page states how the .NET 11 `dotnet` stack binds persistence, deterministic sync, and code analysis. It is for developers who configure a .NET backend in `.litespec/project.yaml`.

## Concepts

### Persistence Binding and Deterministic Sync

The default .NET 11 persistence binding is `postgresql` with `litepersist`. `litespec sync` stays deterministic and non-imperative: it formats YAML records, emits `.litespec/generated/litespec-model.json` for analyzers, syncs agent instructions and skills, and emits pure data tables (`refusal-codes`, `permissions`, `typed-ids`) when no hand-written contract type already owns them. Domain aggregates, value objects, polymorphic unions, handlers, LitePersist maps, and Minimal API endpoints are hand-written cleanly per the skills and verified by `LiteSpec.Analyzers` and `litespec check`.

### Optional Traceability Marks

Traceability marks (`<implements>`, `<follows>`, `<proves>`) are optional in v1. When present, they use XML documentation tags on C# declarations and `-- <follows>migration/<id></follows>` comments in SQL migrations. Code checks also recognize unmarked aggregates, repositories, options classes, LitePersist maps, and handlers by their canonical shapes and module placement.

## Standards

### Read .NET Code Through the Stack Reader

**ID:** `litespec/packs/dotnet/stack#read-net-code-through-the-stack-reader`

**Strength:** required

**Statement:** The .NET stack reader MUST parse module projects, Contracts projects, hosts, LitePersist maps, options classes, handlers, repositories, optional XML documentation marks, and verification results.

**Rationale:** Model checks combine parsed C# syntax trees with YAML records to verify placement, persistence mappings, DI registrations, options contracts, and cross-module boundaries.

**Example:** Running `litespec check --module spending` reads `Claimwick.Spending`, `Claimwick.Spending.Contracts`, and its co-located verification suite in one pass.

**Reviewed for:** Does the .NET stack reader scan module, Contracts, and host roots accurately for both nested module containers and flat module folders?

### Generate Runtime Values from the Records

**ID:** `litespec/packs/dotnet/stack#generate-runtime-values-from-the-records`

**Strength:** required

**Statement:** A domain event `Classification` (when declared) and a domain exception `Code` MUST match the stable codes declared in the module contracts and records.

**Rationale:** Consistent refusal codes across Domain exceptions, `{Module}RefusalCodes`, LitePersist conflict maps, and HTTP ProblemDetails prevent silent code drift across boundaries.

**Example:** `ExpenseReceiptMissingDomainException` returns `SpendingRefusalCodes.ReceiptMissing`, matching `refusal/spending.receipt-missing`.

**Checked by:** `litespec check` reports `runtime-value-drift` when a declared constant differs from its record, and `dotnet build` reports `LS1006` and `LS1007` for malformed exceptions or domain events.

### Generate the Registry, Permissions, and Roles from the Records

**ID:** `litespec/packs/dotnet/stack#generate-the-registry-permissions-and-roles-from-the-records`

**Strength:** required

**Statement:** Generated permission and refusal tables (when emitted by deterministic sync) MUST match the records without duplicate constant names or conflicting handler claims.

**Rationale:** Deterministic sync prevents two records from collapsing onto one constant name or two marked handlers from claiming conflicting use cases for the same message type.

**Example:** `SpendingPermissions` and `SpendingRefusalCodes` expose one constant per declared permission and refusal.

**Checked by:** `dotnet build` reports `LS5009` for duplicate generated constant names, `LS5011` for conflicting use-case claims on one message, and `LS5012` for a role referencing an undeclared permission.

## Conventions

None.
