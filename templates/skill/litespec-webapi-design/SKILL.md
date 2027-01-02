---
name: litespec-webapi-design
description: Design a vertical-slice ASP.NET Core Minimal API endpoint, HTTP request/response wire contract, refusal mapping, webhook anti-corruption boundary, or MCP transport adapter in a LiteSpec .NET backend. Load before adding or restructuring WebApi or Mcp code.
metadata:
  generated-by: litespec
__LITESPEC_RELEASE_METADATA__
---

# WebApi and Transport Design Skill

This skill governs every HTTP endpoint, HTTP request/response wire contract, refusal catalog mapping, external webhook adapter, and MCP transport endpoint in a LiteSpec .NET backend built on ASP.NET Core Minimal APIs and LiteBus. For Application handlers, Options, Dated Rulebooks, and LitePersist maps, load `litespec-application-design`. For pure Domain modeling, load `litespec-domain-design`.

## Vertical-Slice WebApi Directory Layout

Place every HTTP operation in its own vertical-slice folder under `WebApi/<PluralOfAggregateRoot>/<UseCase>/`, reusing the exact `Naming.PluralPascal(rootName)` folder from `Domain/` (`LS1040`):

```text
apps/api/Modules/<Module>/<Product>.<Module>/
  WebApi/
    I<Module>Endpoint.cs                          # Module endpoint marker interface
    <Module>Endpoints.cs                          # Registers all module I<Module>Endpoint implementations
    <Module>RefusalProblemCatalogExtensions.cs    # Maps all module refusal codes onto IRefusalProblemCatalog
    MoneyDto.cs                                   # Shared pure-primitive wire DTOs (only when reused across endpoints)
    <PluralOfAggregateRoot>/
      <UseCase>/
        <UseCase>Endpoint.cs                      # internal sealed class : I<Module>Endpoint
        <UseCase>Request.cs                       # public sealed class (only when the endpoint takes a JSON/query body)
        <UseCase>Response.cs                      # public sealed class (or <UseCase>ResponseItem.cs for streams/lists)
    Webhooks/
      <Webhook>/                                  # Verified third-party webhooks (HMAC + replay window + translation)
```

- **No MVC controllers (`LS2003`):** Never derive from `Controller` or `ControllerBase`.
- **Consistent naming and visibility (`LS2001`, `LS2006`, `LS3005`):** Keep every `<UseCase>Endpoint` `internal sealed` ending in `Endpoint`, implementing `I<Module>Endpoint` (or `IEndpoint`), with explicit constructors (zero primary constructors). Keep `<UseCase>Request`, `<UseCase>Response`, and shared `*Dto` wire contracts `public sealed` using explicit `required` + `init` properties.
- **No dead boilerplate files:** Do not create per-endpoint `*EndpointContract`, `*Permissions`, `*RefusalCodes`, or `WebApi/Refusals/*RefusalFields` files, and do not wrap single files in `Requests/` or `Responses/` subfolders.
- **Keep MCP separate from module `WebApi/` (`LS2056`):** Place MCP transport endpoints under `Mcp/`, never inside `WebApi/`. REST endpoints for a domain aggregate whose name starts with `Mcp` (such as `McpToken`) belong under `WebApi/McpTokens/<UseCase>/`.

## Zero Domain Leakage Across Transport and Carrier Boundaries (`LS2018`, `LS2111`)

HTTP wire contracts (`*Request`, `*Response`, `*Dto`, `*View`) and every Application/Contracts carrier (`*Command`, `*Query`, `*Result`, `*Operation`, `*OperationResult`, `*IntegrationEvent`) stay strictly on CLR wire primitives and plain primitive structural DTOs:

- **Allowed property types:** `Guid`, `string`, `int`, `long`, `decimal`, `double`, `bool`, `DateOnly`, `TimeOnly`, `DateTimeOffset`, `byte[]`, `Uri`, collections/nullables thereof, and plain primitive wire DTOs (such as `MoneyDto { decimal Amount; string Currency; }`, `DateRangeDto { DateOnly From; DateOnly To; }`, `PostalAddressDto`).
- **Forbidden everywhere in `WebApi/`, `ModuleApi/`, `Mcp/`, and on carrier properties (`LS2018`, `LS2111`):**
  - Aggregates (`IAggregateRoot`), entities (`IEntity`), domain states (`IDomainState`), and domain events (`IDomainEvent`).
  - Value objects (`IValueObject`), closed codes (`IClosedCode`, `IClosedCodeValue`), and strongly-typed domain identifiers (`ITypedId`, `IEntityId<T>`).
  - Any type declared in `*.Domain.*`, `*.Kernel`, or `Rulebooks/` (such as `VatBoxCode`, `AccountKind`, `VatTreatmentRule`, `RulebookCoverageReport`, `Money`, `Iban`, `CountryCode`, `LegalForm`, `BusinessId`).
  - Returning Application `*CommandResult` or `*QueryResult` types directly from HTTP endpoints (`LS2018`).
  - Exception: an `IFaultRefusalClassifier` class inside `WebApi/` may reference `DomainException` when classifying domain faults; prefer registering `AddLiteDomainRefusalClassification()` (`LiteDomain.LiteBus`) once in Host composition instead of duplicating per-module classifiers.
- **Zero parsing and zero domain defaults inside `WebApi` or `Mcp`:**
  - Never call `ValueObject.Parse(...)`, `TypedId.From(...)`, or construct `Money`/`PostalAddress` inside an endpoint. Parsing outside `TrySendAsync`/`TryQueryAsync`/`TryMediateAsync` throws `ArgumentException` before LiteBus runs, skips `ICommandValidator<T>`, bypasses `IFaultRefusalClassifier`, and turns client `422` validation errors into HTTP `500`.
  - Never compute domain defaults in an endpoint (such as `legalForm.IsPersonalIncomeTaxed`, default ledger accounts, default currencies, or default VAT treatments). Pass raw optional/primitive inputs straight into the command or operation so `ICommandValidator<T>` validates structure in one pass and Domain factories own parsing and defaulting inside LiteBus.
- **Native `System.Text.Json` and OpenAPI 3.1 without custom VO converter tables:** Because HTTP DTOs and carriers hold only CLR primitives, Host composition needs zero custom `JsonConverter` registries for typed IDs or closed codes and zero custom OpenAPI schema overrides pretending Domain types are strings. Keep only standard UTC timestamp normalization (`UtcDateTimeOffsetJsonConverter`) and minimal OpenAPI numeric/date formatting where needed.

## LiteBus ASP.NET Core Wiring, Security, and Refusals

Route every endpoint through `LiteBus.Extensions.AspNetCore`:

```csharp
private static async Task<IResult> HandleAsync(
    Guid businessId,
    RegisterBankAccountRequest request,
    ICommandMediator commands,
    HttpContext httpContext,
    CancellationToken cancellationToken)
{
    var result = await commands.TrySendAsync(
        new RegisterBankAccountCommand
        {
            BusinessId = businessId,
            Name = request.Name,
            Iban = request.Iban,
            CurrencyCode = request.CurrencyCode,
            LedgerAccountNumber = request.LedgerAccountNumber,
            OpeningBalance = request.OpeningBalance,
        },
        cancellationToken: cancellationToken).ConfigureAwait(false);

    return result.ToHttpResult(
        httpContext,
        value => TypedResults.Created(
            $"/api/businesses/{businessId:D}/banking/accounts/{value!.BankAccountId:D}",
            new RegisterBankAccountResponse
            {
                BankAccountId = value.BankAccountId,
                BusinessId = value.BusinessId,
                Name = value.Name,
                Iban = value.Iban,
                Currency = value.Currency,
                LedgerAccountNumber = value.LedgerAccountNumber,
                CurrentBalance = new MoneyDto { Amount = value.CurrentBalanceAmount, Currency = value.CurrentBalanceCurrency },
                UnmatchedCount = value.UnmatchedCount,
            }));
}
```

- **Exact OpenAPI contract metadata:** Attach `.WithName("<UseCase>")` (PascalCase matching the use case and OpenAPI operationId), `.WithSummary(...)`, `.WithTags(...)`, `.Produces<TResponse>(...)`, and `.ProducesProblem(...)` for every refusal status (`400`, `404`, `409`, `422`).
- **Tenant and actor binding:** Bind tenant identifiers (`businessId`, `organizerId`) from the route and actor identity from the authenticated principal/execution context; never trust caller-supplied actor or cross-tenant IDs in JSON bodies.
- **Authorization and idempotency:** Attach `.RequireAuthorization(<Module>Permissions.*)` (or explicit `.AllowAnonymous()` for public endpoints), and attach `.WithIdempotencyKey()` plus `new CommandMediationSettings().WithIdempotencyKey(httpContext)` on mutating monetary endpoints.
- **Refusal catalog parity (`LS2035`):** Register every module refusal code once in `IRefusalProblemCatalog` inside `<Module>RefusalProblemCatalogExtensions.cs` so Domain and persistence refusals map deterministically to RFC 9457 Problem Details status codes and stable refusal codes.
- **Streaming lists:** Use `IAsyncEnumerable<TResponseItem>` backed by `queries.StreamAsync(...)` for unbounded lists so endpoints stream without buffering.
- **Keep internal commands private:** Never expose internal-only reaction or orchestration commands over HTTP.

## External Webhooks and MCP Transport Adapters

- **External webhooks (`WebApi/Webhooks/<Webhook>/`, `LS2105`):** Verify constant-time HMAC signatures and replay windows at the HTTP edge, then translate vendor-native statuses and payloads into provider-agnostic primitive Application commands (passing generic `ProviderCode`, `ExternalCustomerId`, `ExternalSubscriptionId`). Zero vendor SDK types or vendor names may enter `Application/` or `Domain/`.
- **MCP transport (`Mcp/`, `LS2056`):** Authenticate scoped Bearer tokens (`read`, `draft`), dispatch exclusively through `IMessageMediator` to read/draft `*.Contracts` operations using primitive JSON inputs, serialize primitive `*OperationResult` payloads directly, and never inject `Rulebooks`, `Repositories`, or `Domain` types into `Mcp/` transport code.

## Refuse Five Shortcuts

Do not call `ValueObject.Parse(...)` or `TypedId.From(...)` in an HTTP or MCP endpoint; pass primitives into the Command/Query/Operation so LiteBus validation and refusal classification handle every bad input as `422`.

Do not put `IAggregateRoot`, `IEntity`, `IValueObject`, `IClosedCode`, `ITypedId`, `Kernel`, or `Rulebooks` types on HTTP DTOs or Application/Contracts carriers (`LS2018`, `LS2111`).

Do not register dozens of custom `JsonConverter`s and OpenAPI schema overrides in the Host to disguise leaked Domain types as JSON strings.

Do not return `*CommandResult`, `*QueryResult`, or `Rulebooks` records directly from HTTP endpoints; map to dedicated primitive `WebApi` response types.

Do not group all aggregate routes into one controller-style `*Endpoints.cs` class; keep one vertical-slice folder and `Endpoint` class per HTTP use case.
