# .NET HTTP API

**Stack:** dotnet
**Concern:** web-api

This page states how a .NET 11 backend serves Minimal API endpoints, inbound webhooks, transport models, and HTTP ProblemDetails refusal mappings.

## Concepts

### Vertical-Slice Minimal API Endpoints and Webhooks

Each HTTP endpoint lives in its own vertical-slice folder under `WebApi/{Aggregates}/{UseCase}/` beside dedicated request and response DTOs (`{UseCase}Endpoint.cs`, `{UseCase}Request.cs`, `{UseCase}Response.cs`, or optional `Requests/` and `Responses/` subfolders when a slice has multiple sub-types). Endpoints stay thin: bind typed route/query/body inputs, dispatch through `ICommandMediator` or `IQueryMediator`, and return compile-time `TypedResults` (`LS2019`).

Inbound external webhooks live under `WebApi/Webhooks/{Vendor}/`, verify signatures using module-root `Options/`, and translate raw vendor payloads into provider-agnostic Application commands without referencing Domain types (`LS2018`, `LS2105`).

### ProblemDetails and Refusal Mapping

One global LiteBus exception handler (`AddLiteBusExceptionHandler()`) translates domain refusals and validation errors into RFC 9457 ProblemDetails via `IRefusalProblemCatalog`. Modules register their refusal status mappings in `{Module}RefusalProblemCatalogExtensions` instead of catching domain exceptions inside endpoints.

## Standards

### Exclude MVC Controllers from the Stack

**ID:** `litespec/packs/dotnet/api#exclude-mvc-controllers-from-the-stack`

**Strength:** required

**Applies to:** artifact: any

**Statement:** WebApi code MUST NOT derive from `ControllerBase` or use `[ApiController]`, routing requests strictly through Minimal API endpoints.

**Rationale:** One routing and binding model keeps endpoint signatures, ProblemDetails handling, and OpenAPI generation uniform across every module.

**Checked by:** `dotnet build` reports `LS2003` for MVC controllers in WebApi.

### Convert Money with the Platform Converter

**ID:** `litespec/packs/dotnet/api#convert-money-with-the-platform-converter`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** HTTP transport MUST serialize and deserialize `Money` through the shared Platform JSON converter using an invariant decimal string amount and a three-letter ISO currency code.

**Rationale:** String decimal serialization prevents IEEE-754 floating-point precision loss in JavaScript and JSON clients.

**Example:** `{ "amount": "12.50", "currency": "EUR" }` round-trips identically through the Platform `MoneyJsonConverter`.

**Reviewed for:** Does every `Money` wire field use the Platform converter with a string amount and three-letter currency code?

### Map Failures to Statuses in the Global Exception Handler

**ID:** `litespec/packs/dotnet/api#map-failures-to-statuses-in-the-global-exception-handler`

**Strength:** required

**Applies to:** artifact: port

**Statement:** Refusal codes and unhandled errors MUST map to HTTP statuses centrally through `IRefusalProblemCatalog` and the global `IExceptionHandler`, never via per-endpoint exception catches.

**Rationale:** Central refusal mapping guarantees consistent ProblemDetails payloads and prevents endpoints from leaking internal stack traces in production.

**Example:** `SpendingModule.ConfigureSpendingRefusalProblems` maps `SpendingRefusalCodes` onto `IRefusalProblemCatalog`.

**Checked by:** `dotnet build` reports `LS2035` for generic not-found throws, and `litespec check` reports `refusal-status-drift`.

### Place MCP Tool Adapters in the Mcp Folder

**ID:** `litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder`

**Strength:** required

**Applies to:** artifact: port

**Statement:** MCP tool adapters MUST live under `Mcp/{Aggregates}/{UseCase}/` beside `WebApi/`, with shared plumbing in `Platform/Mcp/` and no MCP tool code inside `WebApi/`.

**Rationale:** Separating HTTP routes from MCP tools keeps both transport surfaces clean and independently discoverable.

**Example:** `Mcp/Expenses/ReimburseExpense/` sits beside `WebApi/Expenses/ReimburseExpense/`.

**Checked by:** `dotnet build` reports `LS2056` for MCP tool types placed under `WebApi/`.

### Keep Endpoint Models in Requests and Responses Folders

**ID:** `litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Each WebApi use-case folder MUST keep its request and response DTOs isolated to that slice (either beside `{UseCase}Endpoint.cs` or in `Requests/` and `Responses/` subfolders) with one primary type per file and zero Domain type references.

**Rationale:** Slice-local transport models prevent cross-endpoint coupling and keep wire contracts decoupled from Domain internals.

**Example:** `WebApi/Expenses/ApproveExpense/` contains `ApproveExpenseEndpoint.cs`, `ApproveExpenseRequest.cs`, and `ApproveExpenseResponse.cs`.

**Checked by:** `dotnet build` reports `LS2006` for cross-slice DTO imports, `LS2018` for Domain types in WebApi, and `LS2019` for endpoints bypassing mediators.

### Register OpenAPI Schema Transformers in Platform

**ID:** `litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform`

**Strength:** required

**Applies to:** artifact: port

**Statement:** The Platform MUST register OpenAPI schema transformers for typed identifiers, strict decimals, `Money`, closed sets, and ProblemDetails responses.

**Rationale:** Accurate OpenAPI schemas allow generated TypeScript clients to consume exact wire types without hand-written wrappers.

**Example:** `Claimwick.Platform/Http/` registers transformers emitting `format: uuid` on typed IDs and string-amount schemas on `Money`.

**Reviewed for:** Does Platform register OpenAPI transformers covering typed IDs, decimals, `Money`, closed sets, and ProblemDetails?

## Conventions

None.
