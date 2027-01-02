# Golden Slice

This walkthrough traces one Storefront use case, `RefundOrder`, from its YAML contract to its Domain aggregate, thin Application handler, LitePersist document map, vertical-slice Minimal API endpoint, LiteVerify suite, and Svelte 5 screen.

## 1. Declare the Behavior Record

Every use case lives under `.litespec/behavior/modules/<module>/aggregates/<plural>/use-cases/<use-case>/`. For Storefront `Ordering`, `ordering.refund-order.yaml` defines inputs, access grant, outcomes, refusal codes, and scenarios:

```yaml
type: use-case
id: use-case/ordering.refund-order
title: Refund Order
summary: >-
  Issues a partial or full refund against a confirmed order without exceeding
  the captured gross total.
kind: command
access:
  grant: permission
  permission: permission/ordering.refund-order
  tenant: own
results:
- id: result/ordering.refund-order.refunded
  title: Refunded
  outcome: success
  meaning: Cumulative refunded amount increases and the order moves to refunded when fully repaid.
- id: result/ordering.refund-order.order-refund-exceeds-total
  title: Refund Exceeds Total
  outcome: refusal
  meaning: Cumulative refunds cannot exceed the order gross total.
```

Run `litespec sync` to format the record at 88 columns and regenerate the deterministic refusal and permission constants.

## 2. Model the Domain Aggregate

In `apps/api/Modules/Ordering/Storefront.Ordering/Domain/Orders/`, place the aggregate root (`Order.cs`), its repository interface (`IOrderRepository.cs`), sealed lifecycle states in `States/`, immutable domain events in `Events/`, sealed domain exceptions in `Exceptions/`, and supporting value objects (`OrderReference.cs`, `OrderTotals.cs`) beside the root.

```csharp
internal sealed class Order : AggregateRoot<OrderId>
{
    public OrderTotals Totals { get; private set; }

    public OrderState State { get; private set; }

    public void Refund(Money amount, DateTimeOffset refundedAt)
    {
        if (State is not OrderConfirmedState)
        {
            throw new OrderStateTransitionInvalidDomainException(Id, State.Code, OrderRefundedState.StateCode);
        }

        Totals = Totals.ApplyRefund(Id, amount);
        if (Totals.IsFullyRefunded)
        {
            State = OrderRefundedState.Create(refundedAt);
        }

        Raise(new OrderRefundedDomainEvent(Id, amount, Totals.RefundedAmount, refundedAt));
    }
}
```

Roslyn rules `LS1001` through `LS1035` verify purity, private value object constructors, sealed states, throwing switch discard arms, zero nullable properties, value object equality, recursive concept-folder organization (`LS1035`), typed IDs, temporal types, and deterministic inputs on every build.

## 3. Write the Thin Application Slice

Place the command, result, validator, and handler together in `Application/Orders/RefundOrder/`:

```csharp
internal sealed class RefundOrderCommandHandler
    : ICommandHandler<RefundOrderCommand, RefundOrderCommandResult>
{
    private readonly IOrderRepository _orders;
    private readonly TimeProvider _clock;

    public RefundOrderCommandHandler(IOrderRepository orders, TimeProvider clock)
    {
        _orders = orders;
        _clock = clock;
    }

    public async Task<RefundOrderCommandResult> HandleAsync(
        RefundOrderCommand command,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.GetByIdAsync(command.OrderId, cancellationToken)
            ?? throw new OrderNotFoundDomainException(command.OrderId);
        var amount = Money.Create(command.Amount, order.Totals.GrossTotal.Currency);
        var refundedAt = _clock.GetUtcNow();
        order.Refund(amount, refundedAt);
        await _orders.StoreAsync(order, cancellationToken);
        return new RefundOrderCommandResult
        {
            OrderId = order.Id,
            State = order.State.Code,
            RefundedAmount = order.Totals.RefundedAmount,
            RemainingRefundable = order.Totals.RemainingRefundable,
            RefundedAt = refundedAt,
        };
    }
}
```

Rules `LS2100`, `LS2062`, and `LS2012` keep handlers thin, free of manual commits, and free of ad-hoc authorization logic.

## 4. Persist With LitePersist

Co-locate `OrderDocumentMap` (`IDocumentMap<Order>`) and `OrderRepository` inside `Infrastructure/Persistence/Orders/`. `LitePersist.SourceGen` generates zero-reflection JSON codecs at compile time and keeps optimistic concurrency enabled (`LS2066`).

## 5. Expose the Minimal API Endpoint

Place `RefundOrderEndpoint`, `RefundOrderRequest`, and `RefundOrderResponse` in `WebApi/Orders/RefundOrder/`. Dispatch through `LiteBus.Extensions.AspNetCore` (`TrySendAsync` and `ToHttpResult`), returning dedicated transport records rather than internal `CommandResult` types.

## 6. Prove With LiteVerify and Bind the Svelte Screen

Add the four proof planes inside `Storefront.Ordering.Verification/`: a Z3 `[Theorem]` in `Theorems/` proving half-up minor-unit VAT arithmetic and the cumulative refund cap, a paired 200-case PCG64 `[Property]` over real `Order` and `OrderTotals` in `Properties/`, a real-aggregate `StateMachine<TState>` `[Simulation]` in `Simulations/`, and observable refusal and `Verify.RaceAsync` concurrent partial-refund boundary proofs in `Domain/` (plus `PostgresTemplate<TState>` savepoint/clone and HTTP wire slices for PostgreSQL-backed modules). Run the suite with `--report-json TestResults/ordering.liteverify.json`, regenerate the OpenAPI TypeScript client for `apps/web/`, compose the LiteUI screen component from its locked page frame and generated screen contract, and run `@liteui/analyzer`, `litespec check`, and `litespec verify` to confirm the complete slice passes green.
