# Application Layer

The Application layer (`apps/api/Modules/<Module>/<Product>.<Module>/Application/`) orchestrates commands, queries, reactions, and jobs through LiteBus 8.3+. Handlers stay thin and delegate business rules to Domain aggregates and read projections to LitePersist `IReadSession`.

## Flat Aggregate-First Vertical Slices

Place each use case directly under `Application/<AggregatePlural>/<UseCase>/` with zero `UseCases/` or `ReadModels/` wrapper folders (`LS2103`):

```text
Application/
  Orders/
    PlaceOrder/
      PlaceOrderCommand.cs
      PlaceOrderCommandResult.cs
      PlaceOrderCommandValidator.cs
      PlaceOrderCommandHandler.cs
    RefundOrder/
      RefundOrderCommand.cs
      RefundOrderCommandResult.cs
      RefundOrderCommandValidator.cs
      RefundOrderCommandHandler.cs
    ListOrders/
      ListOrdersQuery.cs
      ListOrdersQueryResult.cs
      ListOrdersQueryHandler.cs
  Reactions/
    OnOrderConfirmed/
      NotifyFulfillmentOnOrderConfirmedEventHandler.cs
  Jobs/
    ExpireAbandonedDraftOrdersJob.cs
```

Every implementation type is `internal sealed` (`LS2001`), follows its architectural suffix (`LS2005`, `LS2007`, `LS2042`, `LS2061`), and names nested result parts after their owning message (`LS2009`).

## Thin Orchestration and Anti-Cheat Guards

- **Thin command handlers:** A command handler loads the aggregate through its Domain repository, invokes one aggregate method, stages the aggregate with `StoreAsync`, and returns the result. Handlers stay within 20 executable statements, cyclomatic complexity 4, zero imperative loops (`LS2100`), and the constructor dependency budget (`LS2043`).
- **Direct queries:** Query handlers project directly from LitePersist `IReadSession` (or `IStreamQuery<T>`) and never inject write-side `I*Repository` interfaces (`LS2101`).
- **No hidden helpers or loaders:** `ICommandContextLoader`, `IQueryContextLoader`, `IMessageContextLoader`, and `IMessageContext` are banned (`LS2102`). File-scoped helper types in Application or Domain (`LS2098`), nested types inside handlers (`LS2099`), and procedural static classes (`LS2045`) are banned.
- **Pure input validators:** Validators check message shape in memory with zero repository, session, mediator, or port dependencies and declare at least one rule (`LS2064`).
- **Pipeline-owned cross-cutting concerns:** Handlers never authorize themselves (`LS2012`), never inject pipeline collaborators such as `IAccessAuthorizer`, `IAuditTrail`, unit of work, or outbox (`LS2016`, `LS2086`), never commit directly (`LS2062`, `LS2067`), never publish events directly (`LS2021`, `LS2022`), never read static system clocks (`LS2036`), and never throw generic `InvalidOperationException` or resolve services manually (`LS2076`, with automatic CodeFix).

## Module Boundaries and Contracts

- **Inward dependencies:** Application never references Infrastructure, WebApi, or ASP.NET Core types (`LS2018`). File format rendering and parsing live behind Ports in Infrastructure (`LS2027`).
- **Use-case and module isolation:** One use case never references types from another use case folder (`LS2019`). Cross-module access goes exclusively through `<Product>.<Module>.Contracts` (`LS2020`, `LS2029`), which publishes data-only types (`LS2030`) free of Domain types or personal data fields in integration events (`LS2089`).
- **Public surface and Options:** Only `Contracts`, the module entry class (`<Module>Module`), WebApi request/response models, and module-root `Options/` classes are public (`LS2028`). Every `*Options` class under module-root `Options/` is `public sealed` and defines `public const string SectionName` (`LS2104`, with automatic CodeFix) validated via `.ValidateOnStart()`.
- **No hand-written hosted loops:** Declare scheduled work as recurring jobs rather than `BackgroundService` polling loops in modules (`LS2093`), and configure explicit timeouts and resilience on every `HttpClient` registration (`LS2068`).
- **Rulebooks:** Read rulebook tables by role and date through the rulebook model (`LS2038`, `LS2040`), keeping variant sets pure data (`LS2039`). Keep Platform free of module names (`LS2055`).
