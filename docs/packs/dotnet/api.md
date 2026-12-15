# .NET HTTP API

**Stack:** dotnet

**Concern:** web-api

This page states how a .NET backend serves its use cases over HTTP. It is for developers who write endpoints, shape transport models, and map failures to HTTP statuses. One endpoint class serves one route, and one global handler turns every failure into its status.

## Concepts

### Endpoint Classes

Each WebApi endpoint is a small class serving one route operation. It converts HTTP input to an Application command or query, sends that message through the mediator, and maps the result back to HTTP. Each endpoint implements the platform-owned `IEndpoint` contract, which has one method mapping the route on the route builder.

At startup, the platform finds every endpoint in the module assemblies the host adds, and the host maps each one exactly once, in type-name order. The scan uses framework reflection and dependency injection, so no extra scanning package is needed. One global handler maps each thrown failure to its HTTP status and Problem Details body, and endpoints carry no error mapping of their own. A use case run by a provider callback is the exception: its pipeline handler in the module `Infrastructure/Pipeline/` folder carries the use case mark as its endpoint.

### Operation Metadata

The OpenAPI generator builds the published contract from metadata declared on each operation: a stable `operationId` that generated clients use to name their calls, the authorization policies guarding the operation, the request and success shapes, the failure statuses the operation answers, and a summary. Comments on route lambdas stay outside the contract, so this metadata appears explicitly through typed results or `Produces` entries.

### Statuses from Refusal Codes

The specification records each refusal with its stable `code`, its canonical category, and no transport status unless the record states one, and each stack derives the status its transport needs. The global handler is the one place holding the map: a refusal answers its stated status when it states one, and otherwise the status its category decides: `invalid-input` 400, `forbidden` 403 (or the declared 404 disclosure policy), `not-found` 404, `precondition` 422, `conflict` 409, `gone` 410, `rate-limited` 429, and `unavailable` 503. Validation failures answer 400, missing targets answer through the 404 policy, forbidden failures answer 403 or the declared 404 disclosure policy, conflicts and state rejections answer 409, and unexpected failures answer 500 with code `internal_error`. A cancellation from a disconnected request is not reported as an application error.

A project running on LiteBus registers `AddLiteBusExceptionHandler()` instead of writing that mapping itself. The handler answers each refusal from an `IRefusalProblemCatalog` filled with `Map` for each refusal code, `Replace` for a deliberate override, and `MapInvalid` for the status of an invalid result with no code mapping:

```csharp
var catalog = RefusalProblemCatalog.CreateDefault();
catalog.Replace("validation.*", StatusCodes.Status400BadRequest, "Request validation failed");
services.AddSingleton<IRefusalProblemCatalog>(catalog);
services.AddLiteBusExceptionHandler();
```

The default catalog answers a single `validation.*` code with 422, so a project keeping validation failures at 400 replaces that mapping. A domain exception becomes a refusal through the translator registered with `UseRefusalExceptionTranslator<TTranslator>()`, and `IProblemDetailsEnricher` adds members to each problem.

### BFF Authentication and Sessions

Browser traffic signs in through a backend-for-frontend: the browser holds only an HttpOnly, Secure, SameSite cookie naming a server-side session, while the identity tokens stay on the server, outside the browser. The backend exchanges the sign-in code with the identity provider, keeps the tokens on the server, and refreshes them there. Every cookie-authenticated write carries the marker header the API requires, so a forged form post without the header is refused.

A Claimwick approver signs in through the company identity provider and approves an expense from the browser. The browser sends only the session cookie with the approval; the backend holds the tokens, refreshes them when they expire, and the approval write carries the marker header.

### Host Composition

Each host composes its process in `Program.cs`: the `AddPlatform` call, then the `AddModules` call, then the endpoint map, with middleware in registration order. Authentication registered after endpoints misses the request, so the file shows the whole order at a glance. OpenAPI and Scalar map in Development only, and forwarded headers appear only where the deployment boundary uses trusted proxies.

### Typed Bindings Keep Endpoints Thin

A .NET endpoint binds route and query identifiers directly to their typed identifiers through `IParsable<TId>`, so the Claimwick expense route binds `expenseId` to `ExpenseId` with no `Guid` parameter in the signature. The verified session and workspace arrive through the shared Minimal API parameter binder or route-group filter, so the Claimwick approval endpoint receives verified values with no claim reads in the endpoint. Each endpoint returns compile-time `TypedResults`, so the Claimwick read endpoint declares `Ok` and `NotFound` in its signature and the generator reads each status from there.

### Transport Files Sit with Their Use Case

Each `WebApi/{Aggregates}/{UseCase}/` folder holds only its endpoint with its optional request and response, so the Claimwick submit folder holds its endpoint with its transport sub-models in the `Requests/` and `Responses/` subfolders when it holds them, with one top-level type per file. A tool adapter lives in the sibling `Mcp/{Aggregates}/{UseCase}/` folder with its optional `Inputs/` and `Outputs/` subfolders and shared plumbing in `Platform/Mcp/`, so the Claimwick reimburse tool adapter sits beside its HTTP endpoint with no tool code in `WebApi/`. No endpoint carries an empty per-endpoint marker interface for discovery, and `WebApi/` lists no `Domain/` or `Rulebooks/` type.

### OpenAPI Transformers Publish Strict Schemas

The Platform registers OpenAPI schema transformers that derive wire shapes from code, so the Claimwick contract publishes closed sets as `enum` unions, typed identifiers with explicit formats, decimals with strict schema types, and empty operations as `204 No Content` or concrete models. The sign-in consent request the browser calls appears in the same document with its operation metadata, so generated clients model the full flow from consent through approval.

## Standards

### Exclude MVC Controllers from the Stack

**ID:** `litespec/packs/dotnet/api#exclude-mvc-controllers-from-the-stack`

**Strength:** required

**Applies to:** artifact: any

**Statement:** WebApi code MUST NOT route requests through MVC controllers or `ControllerBase`.

**Rationale:** Controllers and endpoint classes route, filter, and map errors through different models. With both in the tree, a reviewer checks two mappings for every behavior, and error responses drift apart. With one model, one place defines how requests reach handlers and how failures reach clients.

**Checked by:** `dotnet build` reports `LS2003` for a WebApi class deriving from `ControllerBase` or carrying `ApiController`.

### Convert Money with the Platform Converter

**ID:** `litespec/packs/dotnet/api#convert-money-with-the-platform-converter`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** WebApi MUST convert `Money` through the platform converter, which writes the amount as an invariant decimal string, reads only a string amount with a three-letter currency code, and registers once through `AddPlatform`.

**Rationale:** A `decimal` property serializes as a JSON number, breaking the wire shape `{ "amount": "12.50", "currency": "EUR" }`. One converter in `Platform/Http`, registered once for the host, keeps every serializer producing the contracted shape, including a test client using default options. It reads only a string amount with a three-letter code, so a number amount or a code of another length is refused instead of parsed.

**Example:**

```csharp
internal sealed class MoneyJsonConverter : JsonConverter<Money>
{
    public override Money? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var amount = document.RootElement.GetProperty("amount").GetString();
        var currency = document.RootElement.GetProperty("currency").GetString();
        if (amount is null || currency is null || currency.Length != 3)
        {
            throw new JsonException("A monetary value carries a string amount with a three-letter currency code.");
        }
        return Money.Create(decimal.Parse(amount, CultureInfo.InvariantCulture), currency);
    }

    public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("amount", value.Amount.ToString(CultureInfo.InvariantCulture));
        writer.WriteString("currency", value.Currency);
        writer.WriteEndObject();
    }
}
```

**Reviewed for:** Does every `Money` value on the wire pass through the platform converter, with a string amount and a three-letter code in both directions? Look at the converters registered for the host and the monetary fields in the contract.

### Map Failures to Statuses in the Global Exception Handler

**ID:** `litespec/packs/dotnet/api#map-failures-to-statuses-in-the-global-exception-handler`

**Strength:** required

**Applies to:** artifact: port

**Statement:** The one `IExceptionHandler` MUST map each failure to the status the exception-to-status map declares for it.

**Rationale:** The one `IExceptionHandler` registered through `AddExceptionHandler` carries the whole map, so each failure reaches the client through the one map. The 500 problem detail names the exception type and message only when the host runs in the Development environment; a hosted environment answers the stable code with no exception detail.

**Example:** The global handler answers an unknown expense with 404 and its problem detail, a malformed expense identifier with 400, and a fault no refusal covers with 500. That 500 carries the exception type and message when the host runs in Development, and the stable `internal_error` code with no exception detail in any other environment.

**Checked by:** `dotnet build` reports `LS2035` for a generic exception thrown after a `Load*`, `Find*`, or `*Lookup*` call returns an absent record, instead of the domain refusal exception for that record, and `litespec model check` reports `refusal-status-drift` (level S) for a refusal catalog that omits a declared refusal code or maps a status that disagrees with the refusal category.

### Bind Typed Identifiers with Parsable Routes

**ID:** `litespec/packs/dotnet/api#bind-typed-identifiers-with-parsable-routes`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A .NET endpoint MUST bind each route and query identifier through `IParsable<TId>` with no raw `Guid` route parameter.

**Rationale:** A raw `Guid` parameter parses inside the endpoint, so each endpoint repeats the same parse and the contract shows a generic string. Parsable binding parses once at the boundary, so the contract shows the identifier shape and a malformed value answers 400 with no handler code.

**Example:** The Claimwick expense route binds `expenseId` to `ExpenseId`. A malformed value answers 400 at binding, and the handler receives only a valid `ExpenseId`.

**Checked by:** `dotnet build` reports `LS2057` for an endpoint handler method binding a route or query identifier as a raw `Guid`.

### Bind Session and Workspace with a Shared Parameter Binder

**ID:** `litespec/packs/dotnet/api#bind-session-and-workspace-with-a-shared-parameter-binder`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A .NET endpoint MUST obtain the verified session and workspace through the shared Minimal API parameter binder or route-group filter with no per-endpoint claim extraction.

**Rationale:** A claim read in each endpoint copies authentication logic across the boundary, so one endpoint checks expiry while another misses it. One shared binder verifies once, so every endpoint receives the same verified values.

**Example:** The Claimwick approval endpoint receives the verified session and workspace from the shared binder. The handler checks the approval rule against those values with no claim code in the endpoint.

**Checked by:** `dotnet build` reports `LS2058` for an endpoint reading the session or claims by hand instead of binding the shared parameter binder.

### Return Typed Results from Each Endpoint

**ID:** `litespec/packs/dotnet/api#return-typed-results-from-each-endpoint`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** A .NET endpoint MUST return compile-time `TypedResults` with no untyped result call.

**Rationale:** An untyped result hides the status in a runtime value, so the generator guesses the contract and a client misses a status. A typed result fixes each status in the signature, so the contract lists every status the endpoint answers.

**Example:** The Claimwick read endpoint declares `Ok` with its response model and `NotFound` with its problem detail. A missing expense answers 404 with the shape the signature states.

**Checked by:** `dotnet build` reports `LS2059` for an endpoint handler returning an untyped result instead of compile-time `TypedResults`.

### Keep Domain Types Out of WebApi

**ID:** `litespec/packs/dotnet/api#keep-domain-types-out-of-webapi`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** WebApi code MUST reference only its own use case message and result, Kernel values, typed identifiers, and Platform `Http/` and `Access/` types.

**Rationale:** A Domain type in WebApi couples the transport to behavior, so a transport edit pulls behavior code with it and the Application guard sits outside the call. The edge converts to the message, so Application decides and WebApi maps.

**Example:** The Claimwick submit endpoint maps its request to the submit command, dispatches it, and maps the command result to the response. It lists no Domain expense type.

**Checked by:** `dotnet build` reports `LS2018` for a WebApi type naming a Domain type or a Rulebooks type.

### Place MCP Tool Adapters in the Mcp Folder

**ID:** `litespec/packs/dotnet/api#place-mcp-tool-adapters-in-the-mcp-folder`

**Strength:** required

**Applies to:** artifact: port

**Statement:** An MCP tool adapter MUST live in `Mcp/{Aggregates}/{UseCase}/` beside `WebApi/` with shared plumbing in `Platform/Mcp/` and no tool code in `WebApi/`.

**Rationale:** An HTTP endpoint and a tool adapter map through different models, so one folder holding both forces a reviewer to check two contracts together. A sibling folder keeps each transport beside the use case it serves, so the HTTP contract stays clean and tool discovery reads one place.

**Example:** The Claimwick reimburse tool adapter lives in `Mcp/Expenses/ReimburseExpense/` while its HTTP endpoint stays in `WebApi/Expenses/ReimburseExpense/`. Shared tool plumbing lives in `Platform/Mcp/`.

**Checked by:** `dotnet build` reports `LS2056` for an `IMcpTool` class or a `*Mcp*` transport type under `WebApi/`.

### Keep Endpoint Models in Requests and Responses Folders

**ID:** `litespec/packs/dotnet/api#keep-endpoint-models-in-requests-and-responses-folders`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Each `WebApi/{Aggregates}/{UseCase}/` and `WebApi/Module/{UseCase}/` folder MUST hold only `{UseCase}Endpoint.cs` at its root, keeping every `{UseCase}Route.cs` (with `[FromRoute]` properties only), `{UseCase}QueryString.cs` (with `[FromQuery(Name = "camelCase")]` properties only, never `*Filter` or GET `*Request`), `{UseCase}Request.cs`, and `{UseCase}Request<Part>.cs` in `Requests/` and every `{UseCase}Response.cs` and `{UseCase}Response<Part>.cs` in `Responses/`, with one top-level type per file and each subfolder created only when it holds a part.

**Rationale:** A loose model beside the endpoint hides its owner, so two use cases grow same-named files that collide in review. A `Requests/` and `Responses/` pair shows what the endpoint carries, so each file holds one type and the namespace tracks its folder. The route and query-string shapes separate routing from filtering at the file level, so a mixed binding reads as a defect before the request reaches the handler.

**Example:** The Claimwick submit folder holds only its endpoint at its root, its route, query string, request, and request parts in `Requests/` under the submit use case `Requests` namespace, and its response with its response parts in `Responses/`. Each file holds one top-level type.

**Reviewed for:** Does every `WebApi/{Aggregates}/{UseCase}/` and `WebApi/Module/{UseCase}/` folder hold only its endpoint at its root with typed models in `Requests/` and `Responses/` with one top-level type per file, route properties bound from the route only, query-string properties bound from the query only, and no `*Filter` or GET `*Request`? Look at each use case WebApi folder.

### Refuse Empty Endpoint Marker Interfaces

**ID:** `litespec/packs/dotnet/api#refuse-empty-endpoint-marker-interfaces`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** An endpoint MUST carry no empty per-endpoint marker interface for discovery or layering.

**Rationale:** An empty interface adds a file with no behavior, so a reader hunts for a contract that states nothing and discovery hides behind per-endpoint types. The platform discovers each endpoint through the shared endpoint contract, so no per-endpoint interface adds meaning.

**Example:** The Claimwick submit endpoint implements the shared endpoint contract directly. No submit marker interface exists beside it.

**Reviewed for:** Does any endpoint carry an empty per-endpoint marker interface? Look at each endpoint declaration beside its use case folder.

### Register OpenAPI Schema Transformers in Platform

**ID:** `litespec/packs/dotnet/api#register-openapi-schema-transformers-in-platform`

**Strength:** required

**Applies to:** artifact: port

**Statement:** The Platform MUST register OpenAPI schema transformers that publish closed sets as `enum` unions, typed identifiers with explicit formats, decimals with strict schema types, and empty responses as `204 No Content` or concrete models.

**Rationale:** Default generation emits generic strings, numbers, and open maps, so clients coerce values and code generators emit loose types. Transformers derive each shape from code, so the contract stays strict with no handwritten copies.

**Example:** The Claimwick contract publishes the review outcome as an `enum`, `ExpenseId` with its format, the total with its strict decimal type, and approval with `204 No Content`. The transformers in `Platform/Http/` produce each shape from code.

**Reviewed for:** Does the Platform register transformers publishing closed sets, typed identifiers, decimals, and empty responses in those shapes with no union or open-map gaps? Look at `Platform/Http/` beside the generated contract.

### Publish Every Client Read Operation in OpenAPI

**ID:** `litespec/packs/dotnet/api#publish-every-client-read-operation-in-openapi`

**Strength:** required

**Applies to:** artifact: endpoint

**Statement:** Every operation a client reads MUST appear in the published OpenAPI document, including the sign-in consent request.

**Rationale:** A client generates its calls from the contract, so a missing operation forces a handwritten call that drifts from the server and skips generated failure models. A published consent request keeps the full sign-in flow in one contract from consent through approval.

**Example:** The Claimwick browser reads the sign-in consent request to start approval. The operation appears with its operation id, authorization, request, success, and problem metadata.

**Reviewed for:** Does every client-read operation including the consent request appear in the published OpenAPI document? Look at the generated document beside the mapped routes.

## Conventions

None.
