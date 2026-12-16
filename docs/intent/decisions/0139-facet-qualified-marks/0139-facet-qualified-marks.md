# Facet-Qualified Implements Marks Across Supporting Artifacts

Every supporting artifact names the facet it implements through a facet-qualified mark, while primary implementation proof keeps the bare record id, so reverse traceability covers supporting files without tripping implementation proof.

## Context

Decision `0103-dotnet-stack-binding` stated that a definition carries no LiteSpec mark and that the handler carries the use case mark. Across multi-module consumers, leaving definitions, validators, message parts, persistence parts, and module entries unmarked broke reverse traceability from code to records, caused false `mark-missing` and `mark-unknown` friction, and prevented tooling and agents from seeing which use case or aggregate a supporting file belongs to. Meanwhile, giving supporting files a bare `<implements><record-id></implements>` mark would conflate supporting artifacts with primary implementation proof and trip `use-case-unimplemented`, because a bare mark asserts that the file proves the record.

## Options

LiteSpec compared 3 options for marking supporting artifacts. The table sets each option against the same two points: what it gains and what it costs.

| Option | Gains | Costs |
|:---|:---|:---|
| Adopt facet-qualified marks across supporting artifacts | Reverse traceability from every supporting file to its record returns, and mark friction disappears while primary implementation proof stays distinct. | Adds a closed facet vocabulary and a new mark grammar that analyzers, generators, templates, and the upgrade command must carry. |
| Keep definitions and supporting files unmarked | No new mark grammar and no change to analyzers or generators. | Reverse traceability from supporting files to records stays broken, and false mark friction continues. |
| Give supporting files bare record-id marks | Every supporting file gains a mark with no new grammar. | Bare marks on supporting files conflate them with primary implementation proof and trip `use-case-unimplemented`. |

## Decision

Supersede Decision `0103-dotnet-stack-binding`'s no-mark clause on definitions with a closed facet-qualified mark grammar `<implements><record-id>#<facet></implements>` across XML docs, `[Implements("...")]` attributes, and TypeScript marks. Primary implementation kinds carry a bare `<record-id>` mark (`ProvesImplementation = true`); supporting artifacts carry a `<record-id>#<facet>` mark (`ProvesImplementation = false`) from the closed facet vocabulary (`#inputs`, `#outputs`, `#validation`, `#parser`, `#mappings`, `#authorization`, `#audit`, `#tenancy`, `#idempotency`, `#hold`, `#request`, `#response`, `#route`, `#query-string`, `#state`, `#entity`, `#value`, `#closed-set`, `#identifier`, `#repository`, `#snapshot`, `#persistence`, `#model`, `#schedule`, `#selection`, `#key`, `#reader`, `#projection`, `#row`, `#options`, `#exception`), plus a bare `module/<id>` mark on an `IModule` entry class (`ModuleEntry`).

## Consequences

A primary implementation mark stays bare and asserts proof (`ProvesImplementation = true`). A supporting artifact names the facet it implements and asserts no proof (`ProvesImplementation = false`), so `use-case-unimplemented` no longer fires on supporting files. Module entry classes carry a bare `module/<id>` mark. `LS5016` reports a mark that uses an invalid or missing facet, and `litespec upgrade --apply` migrates existing supporting files to the facet-qualified grammar. Reverse traceability from code to records now covers definitions, validators, message parts, persistence parts, and module entries.

## Revisit Conditions

This decision reopens when a supporting artifact needs a facet outside the closed vocabulary, or the facet-qualified grammar proves unable to distinguish a supporting artifact from primary implementation proof.