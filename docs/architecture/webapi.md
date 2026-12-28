# WebApi Layer

The WebApi layer (`apps/api/Modules/<Module>/<Product>.<Module>/WebApi/`) exposes HTTP operations as pure ASP.NET Core Minimal API vertical slices wired through `LiteBus.Extensions.AspNetCore`.

## Vertical-Slice Endpoint Layout

Place each HTTP operation in its own folder under `WebApi/<AggregatePlural>/<UseCase>/` beside its dedicated request and response contracts:

```text
WebApi/
  ExpenseClaims/
    SubmitExpenseClaim/
      SubmitExpenseClaimEndpoint.cs   # internal sealed class : IEndpoint
      SubmitExpenseClaimRequest.cs    # public sealed record
      SubmitExpenseClaimResponse.cs   # public sealed record
    ListExpenseClaims/
      ListExpenseClaimsEndpoint.cs
      ListExpenseClaimsResponse.cs
```

- **No MVC controllers:** Never derive from `Controller` or `ControllerBase` (`LS2003`).
- **Endpoint naming and PascalCase OpenAPI IDs:** Every endpoint class implements `IEndpoint`, is `internal sealed` (`LS2001`), ends in `Endpoint` (`LS2006`), and calls `.WithName("<UseCase>")` with a PascalCase operation name matching the OpenAPI contract.
- **Dedicated transport contracts:** Always return dedicated `*Response` models from endpoints; never leak internal `*CommandResult`, `*QueryResult`, Domain entities, or Infrastructure types across HTTP boundaries (`LS2018`).
- **Keep internal commands private:** Commands invoked only by reactions, scheduled jobs, or internal pipelines stay out of `WebApi/`.

## LiteBus ASP.NET Core Wiring

Route requests through `LiteBus.Extensions.AspNetCore` so validation, authorization, idempotency, refusal translation, and Problem Details responses run uniformly:

```csharp
var result = await commandMediator.TrySendAsync(command, cancellationToken);
return result.ToHttpResult(
    ok => Results.Ok(new SubmitExpenseClaimResponse(ok.ClaimId.Value)),
    refusalCatalog);
```

- **Global refusal mapping:** Register module refusals in `IRefusalProblemCatalog` so `DomainException` refusals and missing records map deterministically to RFC 9457 Problem Details status codes and refusal codes (`LS2035`).
- **Idempotency keys:** Attach `.WithIdempotencyKey(...)` on mutating endpoints that require replay safety.
- **Vendor webhooks isolated at the edge:** Place third-party payment or external webhook adapters under `WebApi/Webhooks/` so vendor types never enter Domain or Application (`LS2105`).
- **MCP adapters separate:** Place MCP tool adapters in `Mcp/`, never under `WebApi/` (`LS2056`).
